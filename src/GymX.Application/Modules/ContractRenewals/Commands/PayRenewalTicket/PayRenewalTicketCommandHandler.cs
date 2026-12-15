using System.Text.Json;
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

namespace GymX.Application.Modules.ContractRenewals.Commands.PayRenewalTicket;

public sealed class PayRenewalTicketCommandHandler(
    IMemberRepository memberRepository,
    IMemberPackageRepository memberPackageRepository,
    IContractRenewalRepository renewalRepository,
    IInvoiceRepository invoiceRepository,
    IContractTicketLifecycleService lifecycleService,
    IPaymentService paymentService,
    ICurrentUserService currentUserService,
    INotificationService notificationService,
    IUnitOfWork unitOfWork,
    IElectronicContractRepository electronicContractRepository,
    IDateTimeProvider dateTimeProvider,
    ISender sender,
    ILogger<PayRenewalTicketCommandHandler> logger)
    : IRequestHandler<PayRenewalTicketCommand, Result<TicketPaymentResultDto>>
{
    public async Task<Result<TicketPaymentResultDto>> Handle(
        PayRenewalTicketCommand command,
        CancellationToken cancellationToken)
    {
        var ticket = await renewalRepository.GetByIdAsync(command.TicketId, cancellationToken);
        if (ticket is null)
            return Result.Failure<TicketPaymentResultDto>(ContractTicketErrors.RenewalNotFound);

        if (ticket.Status == RenewalTicketStatus.PendingSignature)
            return Result.Failure<TicketPaymentResultDto>(ElectronicContractErrors.SignatureRequiredBeforePayment);

        if (ticket.Status != RenewalTicketStatus.PendingPayment)
            return Result.Failure<TicketPaymentResultDto>(ContractTicketErrors.NotPendingPayment);

        if (await electronicContractRepository.HasUnsignedContractAsync(
                ElectronicContractDocumentType.Renewal,
                ticket.Id,
                cancellationToken))
        {
            return Result.Failure<TicketPaymentResultDto>(ElectronicContractErrors.SignatureRequiredBeforePayment);
        }

        if (ticket.TotalAmount <= 0m)
            return Result.Failure<TicketPaymentResultDto>(ContractTicketErrors.NoPendingInvoice);

        var memberPackage = await memberPackageRepository.GetByIdAsync(ticket.MemberPackageId, cancellationToken);
        if (memberPackage is null)
            return Result.Failure<TicketPaymentResultDto>(MemberPackageErrors.NotFound);

        var currentUserId = Guid.TryParse(currentUserService.UserId, out var parsedUserId) ? parsedUserId : (Guid?)null;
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
            payerDetail = await memberRepository.GetMemberDetailByIdAsync(ticket.MemberId, cancellationToken);
            invoice = Invoice.Create(
                invoiceNumber,
                InvoiceReferenceType.PackageRenewal,
                ticket.MemberPackageId,
                ticket.GetPreVatAmount(),
                ticket.TotalAmount,
                ticket.MemberId,
                payerDetail?.FullName,
                payerDetail?.PhoneNumber,
                currentUserId,
                ticket.BuildInvoiceDescription());
            isNewInvoice = true;
            existingPayments = [];
        }

        var preservedPayload = existingPayments
            .Select(payment => payment.Payload)
            .FirstOrDefault(payload => !string.IsNullOrWhiteSpace(payload))
            ?? JsonSerializer.Serialize(new PackageRenewalPaymentPayload(
                ticket.NewEndDate,
                ticket.AddedSessions > 0 ? ticket.AddedSessions : null,
                ticket.TotalAmount));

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
            payerDetail ??= await memberRepository.GetMemberDetailByIdAsync(ticket.MemberId, cancellationToken);
            var orderCode = OrderCodeGenerator.NextOrderCode();
            var gatewayResult = await paymentService.CreatePaymentLinkAsync(
                new CreatePaymentRequest(
                    orderCode,
                    invoice.TotalAmount,
                    $"Gia han {ticket.TicketCode}",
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
                TicketType = ContractTicketTypes.Renewal,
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

        var payload = string.IsNullOrWhiteSpace(preservedPayload)
            ? null
            : JsonSerializer.Deserialize<PackageRenewalPaymentPayload>(preservedPayload);
        lifecycleService.ActivateRenewalTicket(ticket, memberPackage, invoice.TotalAmount, payload);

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
            $"đã thu {NotificationFormatter.Currency(invoice.TotalAmount)} cho phiếu {NotificationFormatter.TicketType(ContractTicketTypes.Renewal)} {ticket.TicketCode} (HĐ {invoice.InvoiceNumber}).",
            NotificationType.Payment,
            cancellationToken: cancellationToken);

        return Result.Success(new TicketPaymentResultDto
        {
            TicketId = ticket.Id,
            TicketType = ContractTicketTypes.Renewal,
            TicketCode = ticket.TicketCode,
            Status = ticket.Status,
            PaymentInfo = null
        });
    }
}
