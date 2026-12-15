using System.Text.Json;
using GymX.Application.Common.Interfaces;
using GymX.Application.Common.Interfaces.Repositories;
using GymX.Application.Common.Utilities;
using GymX.Application.Modules.Payments.Commands.HandleWebhook;
using GymX.Application.Modules.Payments.DTOs;
using GymX.Application.Modules.POS.DTOs;
using GymX.Domain.Common.Models;
using GymX.Domain.Constants;
using GymX.Domain.Entities.Finance;
using GymX.Domain.Errors;
using MediatR;

namespace GymX.Application.Modules.POS.Commands.PayDayTicket;

public sealed class PayDayTicketCommandHandler(
    IDayTicketRepository dayTicketRepository,
    IInvoiceRepository invoiceRepository,
    IMemberRepository memberRepository,
    IPaymentService paymentService,
    ICurrentUserService currentUserService,
    INotificationService notificationService,
    IUnitOfWork unitOfWork,
    ISender sender,
    IDateTimeProvider? dateTimeProvider = null) : IRequestHandler<PayDayTicketCommand, Result<DayTicketPaymentResultDto>>
{
    public async Task<Result<DayTicketPaymentResultDto>> Handle(
        PayDayTicketCommand request,
        CancellationToken cancellationToken)
    {
        if (!PaymentMethodType.IsSupportedPaymentMethod(request.PaymentMethod))
            return Result.Failure<DayTicketPaymentResultDto>(PaymentErrors.InvalidMethod);

        var ticket = await dayTicketRepository.GetByIdAsync(request.Id, cancellationToken);
        if (ticket is null)
            return Result.Failure<DayTicketPaymentResultDto>(DayTicketErrors.NotFound);

        if (ticket.Status != TicketStatus.PendingPayment)
            return Result.Failure<DayTicketPaymentResultDto>(DayTicketErrors.NotPendingPayment);

        if (!ticket.InvoiceId.HasValue)
            return Result.Failure<DayTicketPaymentResultDto>(InvoiceErrors.NotFound);

        var invoice = await invoiceRepository.GetByIdAsync(ticket.InvoiceId.Value, cancellationToken);
        if (invoice is null || invoice.Status != InvoiceStatus.Pending)
            return Result.Failure<DayTicketPaymentResultDto>(InvoiceErrors.NotPending);

        var pendingTickets = (await dayTicketRepository.GetByInvoiceIdAsync(invoice.Id, cancellationToken))
            .Where(t => t.Status == TicketStatus.PendingPayment)
            .ToList();
        if (pendingTickets.Count == 0)
            pendingTickets.Add(ticket);

        var existingPayments = await invoiceRepository.GetPaymentsByInvoiceIdAsync(invoice.Id, cancellationToken);
        var preservedPayload = existingPayments.Select(p => p.Payload).FirstOrDefault(p => !string.IsNullOrWhiteSpace(p));
        var cleanupResult = await CancelStalePendingPaymentsAsync(existingPayments, cancellationToken);
        if (!cleanupResult.IsSuccess)
            return Result.Failure<DayTicketPaymentResultDto>(cleanupResult.Error);

        var currentUserId = Guid.TryParse(currentUserService.UserId, out var uid) ? uid : (Guid?)null;
        var normalizedMethod = PaymentMethodType.NormalizePaymentMethod(request.PaymentMethod);

        if (PaymentMethodType.IsOnlineGateway(request.PaymentMethod))
        {
            var buyerEmail = ticket.MemberId.HasValue
                ? (await memberRepository.GetMemberDetailByIdAsync(ticket.MemberId.Value, cancellationToken))?.Email
                : null;
            var orderCode = OrderCodeGenerator.NextOrderCode();
            var gatewayResult = await paymentService.CreatePaymentLinkAsync(
                new CreatePaymentRequest(
                    orderCode,
                    invoice.TotalAmount,
                    $"POS {invoice.InvoiceNumber}",
                    invoice.CustomerName ?? ticket.GuestName ?? "Khach le",
                    buyerEmail,
                    invoice.CustomerPhone ?? ticket.GuestPhone),
                cancellationToken);

            if (!gatewayResult.IsSuccess)
            {
                if (cleanupResult.Value)
                    await unitOfWork.SaveChangesAsync(cancellationToken);

                return Result.Failure<DayTicketPaymentResultDto>(gatewayResult.Error);
            }

            var payloadJson = !string.IsNullOrWhiteSpace(preservedPayload)
                ? preservedPayload
                : JsonSerializer.Serialize(new PosPaymentPayload(pendingTickets.Select(t => t.Id).ToList()));
            var newPayment = Payment.Create(
                invoice.Id, normalizedMethod, invoice.TotalAmount, orderCode.ToString(),
                currentUserId, payloadJson, gatewayResult.Value.ExpiresAt);

            foreach (var pendingTicket in pendingTickets)
            {
                pendingTicket.UpdatePaymentMethod(normalizedMethod);
                dayTicketRepository.Update(pendingTicket);
            }

            await unitOfWork.ExecuteInTransactionAsync(async () =>
            {
                await invoiceRepository.AddPaymentAsync(newPayment, cancellationToken);
                await unitOfWork.SaveChangesAsync(cancellationToken);
            }, cancellationToken);

            return Result.Success(new DayTicketPaymentResultDto
            {
                TicketId = ticket.Id,
                TicketCode = ticket.TicketCode,
                Status = ticket.Status,
                InvoiceId = invoice.Id,
                InvoiceNumber = invoice.InvoiceNumber,
                TotalAmount = invoice.TotalAmount,
                PaymentInfo = PaymentGatewayInfoDto.FromGateway(gatewayResult.Value, invoice, invoice.TotalAmount)
            });
        }

        var nowUtc = dateTimeProvider?.UtcNow ?? DateTime.UtcNow;
        invoice.MarkAsPaid();
        var cashPayment = Payment.CreateSuccess(invoice.Id, normalizedMethod, invoice.TotalAmount, nowUtc, $"PAY-{invoice.InvoiceNumber}", currentUserId);

        foreach (var pendingTicket in pendingTickets)
        {
            pendingTicket.UpdatePaymentMethod(normalizedMethod);
            pendingTicket.Activate();
            dayTicketRepository.Update(pendingTicket);
        }

        await unitOfWork.ExecuteInTransactionAsync(async () =>
        {
            await invoiceRepository.AddPaymentAsync(cashPayment, cancellationToken);
            await invoiceRepository.UpdateAsync(invoice, cancellationToken);
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }, cancellationToken);

        await notificationService.NotifyActivityAsync(
            "Thanh toán vé ngày",
            $"đã thu {NotificationFormatter.Currency(invoice.TotalAmount)} ({NotificationFormatter.PaymentMethod(normalizedMethod)}) cho vé {ticket.TicketCode} (HĐ {invoice.InvoiceNumber}).",
            NotificationType.Payment,
            cancellationToken: cancellationToken);

        return Result.Success(new DayTicketPaymentResultDto
        {
            TicketId = ticket.Id,
            TicketCode = ticket.TicketCode,
            Status = ticket.Status,
            InvoiceId = invoice.Id,
            InvoiceNumber = invoice.InvoiceNumber,
            TotalAmount = invoice.TotalAmount,
            PaymentInfo = null
        });
    }

    private async Task<Result<bool>> CancelStalePendingPaymentsAsync(
        IReadOnlyList<Payment> existingPayments,
        CancellationToken cancellationToken)
    {
        var cancelledAny = false;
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
                        return Result.Failure<bool>(PaymentErrors.AlreadyPaidOnGateway);
                    }

                    await paymentService.CancelPaymentAsync(previousOrderCode, cancellationToken);
                }
                catch
                {
                }
            }

            previousPayment.Cancel();
            cancelledAny = true;
        }

        return Result.Success(cancelledAny);
    }
}
