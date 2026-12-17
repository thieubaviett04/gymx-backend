using System.Text.Json;
using GymX.Application.Common.Interfaces;
using GymX.Application.Common.Interfaces.Repositories;
using GymX.Application.Common.Utilities;
using GymX.Application.Modules.Contracts.DTOs.Response;
using GymX.Application.Modules.Payments.Commands.HandleWebhook;
using GymX.Application.Modules.Payments.DTOs;
using GymX.Domain.Common.Models;
using GymX.Domain.Constants;
using GymX.Domain.Constants.Contracts;
using GymX.Domain.Entities.Finance;
using GymX.Domain.Errors;
using MediatR;
using Microsoft.Extensions.Logging;

namespace GymX.Application.Modules.ContractFreezes.Commands.PayFreezeTicket;

public sealed class PayFreezeTicketCommandHandler(
    IMemberRepository memberRepository,
    IMemberPackageRepository memberPackageRepository,
    IContractFreezeRepository freezeRepository,
    IInvoiceRepository invoiceRepository,
    IContractTicketLifecycleService lifecycleService,
    IPaymentService paymentService,
    ICurrentUserService currentUserService,
    INotificationService notificationService,
    IUnitOfWork unitOfWork,
    IDateTimeProvider dateTimeProvider,
    ISender sender,
    ILogger<PayFreezeTicketCommandHandler> logger)
    : IRequestHandler<PayFreezeTicketCommand, Result<TicketPaymentResultDto>>
{
    public async Task<Result<TicketPaymentResultDto>> Handle(
        PayFreezeTicketCommand command,
        CancellationToken cancellationToken)
    {
        var ticket = await freezeRepository.GetByIdAsync(command.TicketId, cancellationToken);
        if (ticket is null)
            return Result.Failure<TicketPaymentResultDto>(ContractTicketErrors.FreezeNotFound);

        if (ticket.Status != FreezeTicketStatus.PendingPayment)
            return Result.Failure<TicketPaymentResultDto>(ContractTicketErrors.NotPendingPayment);

        if (!ticket.InvoiceId.HasValue || ticket.TotalAmount <= 0m)
            return Result.Failure<TicketPaymentResultDto>(ContractTicketErrors.NoPendingInvoice);

        var memberPackage = await memberPackageRepository.GetByIdAsync(ticket.MemberPackageId, cancellationToken);
        if (memberPackage is null)
            return Result.Failure<TicketPaymentResultDto>(MemberPackageErrors.NotFound);

        var invoice = await invoiceRepository.GetByIdAsync(ticket.InvoiceId.Value, cancellationToken);
        if (invoice is null || invoice.Status != InvoiceStatus.Pending)
            return Result.Failure<TicketPaymentResultDto>(InvoiceErrors.NotPending);

        var existingPayments = await invoiceRepository.GetPaymentsByInvoiceIdAsync(invoice.Id, cancellationToken);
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

        var currentUserId = Guid.TryParse(currentUserService.UserId, out var parsedUserId) ? parsedUserId : (Guid?)null;
        if (PaymentMethodType.IsOnlineGateway(command.PaymentMethod))
        {
            var payerDetail = await memberRepository.GetMemberDetailByIdAsync(ticket.MemberId, cancellationToken);
            var orderCode = OrderCodeGenerator.NextOrderCode();
            var gatewayResult = await paymentService.CreatePaymentLinkAsync(
                new CreatePaymentRequest(
                    orderCode,
                    invoice.TotalAmount,
                    $"Bao luu {ticket.TicketCode}",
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
                await invoiceRepository.AddPaymentAsync(gatewayPayment, cancellationToken);
                await unitOfWork.SaveChangesAsync(cancellationToken);
            }, cancellationToken);

            return Result.Success(new TicketPaymentResultDto
            {
                TicketId = ticket.Id,
                TicketType = ContractTicketTypes.Freeze,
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

        var activateNow = ticket.FreezeStartDate <= dateTimeProvider.TodayVietnam;
        if (!string.IsNullOrWhiteSpace(preservedPayload) &&
            preservedPayload.Contains(nameof(PackageFreezePaymentPayload.FreezeTicketId), StringComparison.Ordinal))
        {
            var freezePayload = JsonSerializer.Deserialize<PackageFreezePaymentPayload>(preservedPayload);
            activateNow = freezePayload?.ActivateImmediately ?? activateNow;
        }

        lifecycleService.ActivateFreezeTicket(ticket, memberPackage, invoice.TotalAmount, activateNow);

        await unitOfWork.ExecuteInTransactionAsync(async () =>
        {
            await invoiceRepository.UpdateAsync(invoice, cancellationToken);
            await invoiceRepository.AddPaymentAsync(cashPayment, cancellationToken);
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }, cancellationToken);

        await notificationService.NotifyActivityAsync(
            "Thanh toán phiếu nghiệp vụ",
            $"đã thu {NotificationFormatter.Currency(invoice.TotalAmount)} cho phiếu {NotificationFormatter.TicketType(ContractTicketTypes.Freeze)} {ticket.TicketCode} (HĐ {invoice.InvoiceNumber}).",
            NotificationType.Payment,
            cancellationToken: cancellationToken);

        return Result.Success(new TicketPaymentResultDto
        {
            TicketId = ticket.Id,
            TicketType = ContractTicketTypes.Freeze,
            TicketCode = ticket.TicketCode,
            Status = ticket.Status,
            PaymentInfo = null
        });
    }
}
