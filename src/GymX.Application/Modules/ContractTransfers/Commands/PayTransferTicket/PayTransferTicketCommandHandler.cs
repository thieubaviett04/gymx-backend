using GymX.Application.Common.Interfaces;
using GymX.Application.Common.Interfaces.Repositories;
using GymX.Application.Common.Utilities;
using GymX.Application.Modules.Contracts.DTOs.Response;
using GymX.Application.Modules.Members.DTOs.Response;
using GymX.Application.Modules.Payments.Commands.HandleWebhook;
using GymX.Application.Modules.Payments.DTOs;
using GymX.Domain.Common.Models;
using GymX.Domain.Constants;
using GymX.Domain.Constants.Contracts;
using GymX.Domain.Constants.Finance;
using GymX.Domain.Entities.Finance;
using GymX.Domain.Errors;
using MediatR;
using Microsoft.Extensions.Logging;

namespace GymX.Application.Modules.ContractTransfers.Commands.PayTransferTicket;

public sealed class PayTransferTicketCommandHandler(
    IMemberRepository memberRepository,
    IMemberPackageRepository memberPackageRepository,
    IContractTransferRepository transferRepository,
    IInvoiceRepository invoiceRepository,
    IContractTicketLifecycleService lifecycleService,
    IPaymentService paymentService,
    ICurrentUserService currentUserService,
    INotificationService notificationService,
    IUnitOfWork unitOfWork,
    IElectronicContractRepository electronicContractRepository,
    IDateTimeProvider dateTimeProvider,
    ISender sender,
    ILogger<PayTransferTicketCommandHandler> logger)
    : IRequestHandler<PayTransferTicketCommand, Result<TicketPaymentResultDto>>
{
    public async Task<Result<TicketPaymentResultDto>> Handle(
        PayTransferTicketCommand command,
        CancellationToken cancellationToken)
    {
        var ticket = await transferRepository.GetByIdAsync(command.TicketId, cancellationToken);
        if (ticket is null)
            return Result.Failure<TicketPaymentResultDto>(ContractTicketErrors.TransferNotFound);

        if (ticket.Status == TransferTicketStatus.PendingSignature)
            return Result.Failure<TicketPaymentResultDto>(ElectronicContractErrors.SignatureRequiredBeforePayment);

        if (ticket.Status != TransferTicketStatus.PendingPayment)
            return Result.Failure<TicketPaymentResultDto>(ContractTicketErrors.NotPendingPayment);

        if (await electronicContractRepository.HasUnsignedContractAsync(
                ElectronicContractDocumentType.Transfer,
                ticket.Id,
                cancellationToken))
        {
            return Result.Failure<TicketPaymentResultDto>(ElectronicContractErrors.SignatureRequiredBeforePayment);
        }

        if (ticket.TotalAmount <= 0m)
            return Result.Failure<TicketPaymentResultDto>(ContractTicketErrors.NoPendingInvoice);

        var sourcePackage = await memberPackageRepository.GetByIdAsync(ticket.SourceMemberPackageId, cancellationToken);
        if (sourcePackage is null)
            return Result.Failure<TicketPaymentResultDto>(MemberPackageErrors.NotFound);

        if (!ticket.TargetMemberPackageId.HasValue && sourcePackage.Status != MemberPackageStatus.Active)
            return Result.Failure<TicketPaymentResultDto>(MemberPackageErrors.NotActive);

        var currentUserId = Guid.TryParse(currentUserService.UserId, out var parsedUserId) ? parsedUserId : (Guid?)null;
        var payerMemberId = ticket.ResolvePayerMemberId();
        Invoice invoice;
        var isNewInvoice = false;
        IReadOnlyList<Payment> existingPayments;
        MemberDetailDto? payerDetail = null;

        if (ticket.InvoiceId.HasValue)
        {
            var existingInvoice = await invoiceRepository.GetByIdAsync(ticket.InvoiceId.Value, cancellationToken);
            if (existingInvoice is null || existingInvoice.Status != InvoiceStatus.Pending)
                return Result.Failure<TicketPaymentResultDto>(InvoiceErrors.NotPending);

            invoice = existingInvoice;
            existingPayments = await invoiceRepository.GetPaymentsByInvoiceIdAsync(invoice.Id, cancellationToken);
        }
        else
        {
            var invoiceNumber = await invoiceRepository.GenerateNextInvoiceNumberAsync(
                dateTimeProvider.TodayVietnam,
                cancellationToken);
            payerDetail = await memberRepository.GetMemberDetailByIdAsync(payerMemberId, cancellationToken);
            invoice = Invoice.Create(
                invoiceNumber,
                InvoiceReferenceType.PackageTransfer,
                ticket.SourceMemberPackageId,
                ticket.GetPreVatAmount(),
                ticket.TotalAmount,
                payerMemberId,
                payerDetail?.FullName,
                payerDetail?.PhoneNumber,
                currentUserId,
                ticket.BuildInvoiceDescription());
            isNewInvoice = true;
            existingPayments = [];
        }

        var preservedPayload = existingPayments
            .Select(payment => payment.Payload)
            .FirstOrDefault(payload => !string.IsNullOrWhiteSpace(payload));

        var cancelledAnyPending = false;
        foreach (var previousPayment in existingPayments.Where(payment => payment.Status == PaymentTransactionStatus.Pending))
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
                catch (Exception gatewayException)
                {
                    logger.LogWarning(
                        gatewayException,
                        "Không thể hủy hoặc kiểm tra giao dịch cổng thanh toán cũ {OrderCode}",
                        previousOrderCode);
                }
            }

            previousPayment.Cancel();
            cancelledAnyPending = true;
        }

        if (PaymentMethodType.IsOnlineGateway(command.PaymentMethod))
        {
            payerDetail ??= await memberRepository.GetMemberDetailByIdAsync(payerMemberId, cancellationToken);
            var orderCode = OrderCodeGenerator.NextOrderCode();
            var gatewayResult = await paymentService.CreatePaymentLinkAsync(
                new CreatePaymentRequest(
                    orderCode,
                    invoice.TotalAmount,
                    $"Sang nhuong {ticket.TicketCode}",
                    payerDetail?.FullName ?? invoice.CustomerName,
                    payerDetail?.Email,
                    payerDetail?.PhoneNumber ?? invoice.CustomerPhone),
                cancellationToken);

            if (!gatewayResult.IsSuccess)
            {
                if (cancelledAnyPending)
                    await unitOfWork.SaveChangesAsync(cancellationToken);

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

            await unitOfWork.ExecuteInTransactionAsync(async () =>
            {
                if (isNewInvoice)
                {
                    await invoiceRepository.AddAsync(invoice, cancellationToken);
                    ticket.AttachInvoice(invoice.Id);
                }

                await invoiceRepository.AddPaymentAsync(gatewayPayment, cancellationToken);
                await unitOfWork.SaveChangesAsync(cancellationToken);
            }, cancellationToken);

            return Result.Success(new TicketPaymentResultDto
            {
                TicketId = ticket.Id,
                TicketType = ContractTicketTypes.Transfer,
                TicketCode = ticket.TicketCode,
                Status = ticket.Status,
                PaymentInfo = PaymentGatewayInfoDto.FromGateway(gatewayResult.Value, invoice, invoice.TotalAmount)
            });
        }

        invoice.MarkAsPaid();
        var cashPayment = Payment.CreateSuccess(
            invoice.Id,
            PaymentMethodType.Cash,
            invoice.TotalAmount,
            dateTimeProvider.UtcNow,
            $"PAY-{invoice.InvoiceNumber}",
            currentUserId);

        var materialized = await lifecycleService.MaterializeOrActivateTransferTicketAsync(
            ticket,
            sourcePackage,
            invoice.TotalAmount,
            currentUserId,
            currentUserService.Email ?? ElectronicContractDefaults.SystemActorName,
            cancellationToken);
        if (!materialized)
            return Result.Failure<TicketPaymentResultDto>(MemberPackageErrors.NotActive);

        await unitOfWork.ExecuteInTransactionAsync(async () =>
        {
            if (isNewInvoice)
            {
                await invoiceRepository.AddAsync(invoice, cancellationToken);
                ticket.AttachInvoice(invoice.Id);
            }
            else
            {
                await invoiceRepository.UpdateAsync(invoice, cancellationToken);
            }

            await invoiceRepository.AddPaymentAsync(cashPayment, cancellationToken);
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }, cancellationToken);

        await notificationService.NotifyActivityAsync(
            "Thanh toán phiếu nghiệp vụ",
            $"đã thu {NotificationFormatter.Currency(invoice.TotalAmount)} cho phiếu {NotificationFormatter.TicketType(ContractTicketTypes.Transfer)} {ticket.TicketCode} (HĐ {invoice.InvoiceNumber}).",
            NotificationType.Payment,
            cancellationToken: cancellationToken);

        return Result.Success(new TicketPaymentResultDto
        {
            TicketId = ticket.Id,
            TicketType = ContractTicketTypes.Transfer,
            TicketCode = ticket.TicketCode,
            Status = ticket.Status,
            PaymentInfo = null
        });
    }
}
