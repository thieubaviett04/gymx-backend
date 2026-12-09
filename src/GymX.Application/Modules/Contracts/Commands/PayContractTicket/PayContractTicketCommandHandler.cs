using System.Text.Json;
using GymX.Application.Common.Helpers;
using GymX.Application.Common.Interfaces;
using GymX.Application.Common.Interfaces.Repositories;
using GymX.Application.Modules.Contracts.DTOs.Response;
using GymX.Application.Modules.Payments.Commands.HandleWebhook;
using GymX.Application.Modules.Payments.DTOs;
using GymX.Domain.Common.Models;
using GymX.Domain.Constants;
using GymX.Domain.Constants.Finance;
using GymX.Domain.Constants.Contracts;
using GymX.Domain.Entities.Finance;
using GymX.Domain.Entities.Members;
using GymX.Domain.Errors;
using MediatR;

namespace GymX.Application.Modules.Contracts.Commands.PayContractTicket;

public sealed class PayContractTicketCommandHandler(
    IMemberRepository memberRepository,
    IMemberPackageRepository memberPackageRepository,
    IContractRenewalRepository renewalRepository,
    IContractFreezeRepository freezeRepository,
    IContractTransferRepository transferRepository,
    IInvoiceRepository invoiceRepository,
    IContractTicketLifecycleService lifecycleService,
    IPaymentService paymentService,
    ICurrentUserService currentUserService,
    INotificationService notificationService,
    IUnitOfWork unitOfWork,
    ISender sender)
    : IRequestHandler<PayContractTicketCommand, Result<TicketPaymentResultDto>>
{
    public async Task<Result<TicketPaymentResultDto>> Handle(
        PayContractTicketCommand command,
        CancellationToken cancellationToken)
    {
        var normalizedType = command.TicketType.Trim().ToUpperInvariant();
        if (normalizedType is not (ContractTicketTypes.Renewal or ContractTicketTypes.Freeze or ContractTicketTypes.Transfer))
        {
            return Result.Failure<TicketPaymentResultDto>(ContractTicketErrors.InvalidType);
        }

        MemberPackageRenewalHistory? renewalTicket = null;
        MemberPackageFreezeHistory? freezeTicket = null;
        MemberPackageTransferHistory? transferTicket = null;

        Guid? invoiceId;
        Guid payerMemberId;
        Guid targetPackageId;
        string ticketCode;
        string currentStatus;
        decimal totalAmount;
        string descriptionPrefix;

        switch (normalizedType)
        {
            case ContractTicketTypes.Renewal:
                renewalTicket = await renewalRepository.GetByIdAsync(command.TicketId, cancellationToken);
                if (renewalTicket is null)
                    return Result.Failure<TicketPaymentResultDto>(ContractTicketErrors.RenewalNotFound);
                invoiceId = renewalTicket.InvoiceId;
                payerMemberId = renewalTicket.MemberId;
                targetPackageId = renewalTicket.MemberPackageId;
                ticketCode = renewalTicket.TicketCode;
                currentStatus = renewalTicket.Status;
                totalAmount = renewalTicket.TotalAmount;
                descriptionPrefix = $"Gia han {ticketCode}";
                break;

            case ContractTicketTypes.Freeze:
                freezeTicket = await freezeRepository.GetByIdAsync(command.TicketId, cancellationToken);
                if (freezeTicket is null)
                    return Result.Failure<TicketPaymentResultDto>(ContractTicketErrors.FreezeNotFound);
                invoiceId = freezeTicket.InvoiceId;
                payerMemberId = freezeTicket.MemberId;
                targetPackageId = freezeTicket.MemberPackageId;
                ticketCode = freezeTicket.TicketCode;
                currentStatus = freezeTicket.Status;
                totalAmount = freezeTicket.TotalAmount;
                descriptionPrefix = $"Bao luu {ticketCode}";
                break;

            default:
                transferTicket = await transferRepository.GetByIdAsync(command.TicketId, cancellationToken);
                if (transferTicket is null)
                    return Result.Failure<TicketPaymentResultDto>(ContractTicketErrors.TransferNotFound);
                invoiceId = transferTicket.InvoiceId;
                payerMemberId = transferTicket.FeePayer == "SENDER"
                    ? transferTicket.SourceMemberId
                    : transferTicket.TargetMemberId;
                targetPackageId = transferTicket.SourceMemberPackageId;
                ticketCode = transferTicket.TicketCode;
                currentStatus = transferTicket.Status;
                totalAmount = transferTicket.TotalAmount;
                descriptionPrefix = $"Sang nhuong {ticketCode}";
                break;
        }

        if (currentStatus != RenewalTicketStatus.PendingPayment)
        {
            return Result.Failure<TicketPaymentResultDto>(ContractTicketErrors.NotPendingPayment);
        }

        if (totalAmount <= 0m || !invoiceId.HasValue)
        {
            return Result.Failure<TicketPaymentResultDto>(ContractTicketErrors.NoPendingInvoice);
        }

        var invoice = await invoiceRepository.GetByIdAsync(invoiceId.Value, cancellationToken);
        if (invoice is null || invoice.Status != InvoiceStatus.Pending)
        {
            return Result.Failure<TicketPaymentResultDto>(InvoiceErrors.NotPending);
        }

        var memberPackage = await memberPackageRepository.GetByIdAsync(targetPackageId, cancellationToken);
        if (memberPackage is null)
        {
            return Result.Failure<TicketPaymentResultDto>(MemberPackageErrors.NotFound);
        }

        if (normalizedType == ContractTicketTypes.Transfer &&
            transferTicket is not null &&
            !transferTicket.TargetMemberPackageId.HasValue &&
            memberPackage.Status != MemberPackageStatus.Active)
        {
            return Result.Failure<TicketPaymentResultDto>(MemberPackageErrors.NotActive);
        }

        var existingPayments = await invoiceRepository.GetPaymentsByInvoiceIdAsync(invoice.Id, cancellationToken);
        var preservedPayload = existingPayments
            .Select(p => p.Payload)
            .FirstOrDefault(p => !string.IsNullOrWhiteSpace(p));
        var cancelledAnyPendingPayment = false;

        foreach (var previousPayment in existingPayments.Where(p => p.Status == PaymentTransactionStatus.Pending))
        {
            if (long.TryParse(previousPayment.GatewayTransactionRef, out var previousOrderCode))
            {
                try
                {
                    var statusResult = await paymentService.GetPaymentStatusAsync(previousOrderCode, cancellationToken);
                    if (statusResult.IsSuccess &&
                        string.Equals(statusResult.Value, InvoiceStatus.Paid, StringComparison.OrdinalIgnoreCase))
                    {
                        await sender.Send(new HandlePaymentWebhookCommand(previousOrderCode, true), cancellationToken);
                        return Result.Failure<TicketPaymentResultDto>(PaymentErrors.AlreadyPaidOnGateway);
                    }

                    await paymentService.CancelPaymentAsync(previousOrderCode, cancellationToken);
                }
                catch
                {
                }
            }

            previousPayment.Cancel();
            cancelledAnyPendingPayment = true;
        }

        var currentUserId = Guid.TryParse(currentUserService.UserId, out var uid) ? uid : (Guid?)null;
        var isOnlineGateway = PaymentGatewayHelper.IsOnlineGateway(command.PaymentMethod);

        if (isOnlineGateway)
        {
            var payerDetail = await memberRepository.GetMemberDetailByIdAsync(payerMemberId, cancellationToken);
            var orderCode = OrderCodeGenerator.NextOrderCode();
            var gatewayResult = await paymentService.CreatePaymentLinkAsync(
                new CreatePaymentRequest(
                    OrderCode: orderCode,
                    Amount: invoice.TotalAmount,
                    Description: descriptionPrefix,
                    BuyerName: payerDetail?.FullName ?? invoice.CustomerName,
                    BuyerEmail: payerDetail?.Email,
                    BuyerPhone: payerDetail?.PhoneNumber ?? invoice.CustomerPhone),
                cancellationToken);

            if (!gatewayResult.IsSuccess)
            {
                if (cancelledAnyPendingPayment)
                {
                    await unitOfWork.SaveChangesAsync(cancellationToken);
                }
                return Result.Failure<TicketPaymentResultDto>(gatewayResult.Error);
            }

            var gatewayPayment = Payment.Create(
                invoice.Id,
                PaymentMethodType.VietQr,
                invoice.TotalAmount,
                orderCode.ToString(),
                currentUserId,
                preservedPayload,
                gatewayResult.Value.ExpiresAt);

            var paymentInfo = PaymentGatewayHelper.ToInfoDto(gatewayResult.Value, invoice, invoice.TotalAmount);

            await unitOfWork.ExecuteInTransactionAsync(async () =>
            {
                await invoiceRepository.AddPaymentAsync(gatewayPayment, cancellationToken);
                await unitOfWork.SaveChangesAsync(cancellationToken);
            }, cancellationToken);

            return Result.Success(new TicketPaymentResultDto
            {
                TicketId = command.TicketId,
                TicketType = normalizedType,
                TicketCode = ticketCode,
                Status = currentStatus,
                PaymentInfo = paymentInfo
            });
        }

        var nowUtc = DateTime.UtcNow;
        var vnToday = DateOnly.FromDateTime(nowUtc.AddHours(7));
        invoice.MarkAsPaid();
        var cashPayment = Payment.CreateSuccess(
            invoice.Id,
            PaymentMethodType.Cash,
            invoice.TotalAmount,
            nowUtc,
            $"PAY-{invoice.InvoiceNumber}",
            currentUserId);

        switch (normalizedType)
        {
            case ContractTicketTypes.Renewal when renewalTicket is not null:
                PackageRenewalPaymentPayload? renewalPayload = null;
                if (!string.IsNullOrWhiteSpace(preservedPayload))
                {
                    renewalPayload = JsonSerializer.Deserialize<PackageRenewalPaymentPayload>(preservedPayload);
                }
                lifecycleService.ActivateRenewalTicket(renewalTicket, memberPackage, invoice.TotalAmount, renewalPayload);
                currentStatus = renewalTicket.Status;
                break;

            case ContractTicketTypes.Freeze when freezeTicket is not null:
                var activateFreezeNow = freezeTicket.FreezeStartDate <= vnToday;
                if (!string.IsNullOrWhiteSpace(preservedPayload) &&
                    preservedPayload.Contains("FreezeTicketId", StringComparison.Ordinal))
                {
                    var freezePayload = JsonSerializer.Deserialize<PackageFreezePaymentPayload>(preservedPayload);
                    if (freezePayload is not null)
                    {
                        activateFreezeNow = freezePayload.ActivateImmediately;
                    }
                }
                lifecycleService.ActivateFreezeTicket(freezeTicket, memberPackage, invoice.TotalAmount, activateFreezeNow);
                currentStatus = freezeTicket.Status;
                break;

            case ContractTicketTypes.Transfer when transferTicket is not null:
                var materialized = await lifecycleService.MaterializeOrActivateTransferTicketAsync(
                    transferTicket,
                    memberPackage,
                    invoice.TotalAmount,
                    currentUserId,
                    currentUserService.Email ?? "System",
                    cancellationToken);
                if (!materialized)
                {
                    return Result.Failure<TicketPaymentResultDto>(MemberPackageErrors.NotActive);
                }
                currentStatus = transferTicket.Status;
                break;
        }

        await unitOfWork.ExecuteInTransactionAsync(async () =>
        {
            await invoiceRepository.AddPaymentAsync(cashPayment, cancellationToken);
            await invoiceRepository.UpdateAsync(invoice, cancellationToken);
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }, cancellationToken);

        await notificationService.NotifyActivityAsync(
            "Thanh toán phiếu nghiệp vụ",
            $"đã thu {NotificationFormatter.Currency(invoice.TotalAmount)} cho phiếu {NotificationFormatter.TicketType(normalizedType)} {ticketCode} (HĐ {invoice.InvoiceNumber}).",
            NotificationType.Payment,
            cancellationToken: cancellationToken);

        return Result.Success(new TicketPaymentResultDto
        {
            TicketId = command.TicketId,
            TicketType = normalizedType,
            TicketCode = ticketCode,
            Status = currentStatus,
            PaymentInfo = null
        });
    }
}
