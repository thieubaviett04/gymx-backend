using System.Text.Json;
using GymX.Application.Common.Helpers;
using GymX.Application.Common.Interfaces;
using GymX.Application.Common.Interfaces.Repositories;
using GymX.Application.Modules.Payments.Commands.HandleWebhook;
using GymX.Application.Modules.Payments.DTOs;
using GymX.Application.Modules.POS.DTOs;
using GymX.Domain.Common.Models;
using GymX.Domain.Constants;
using GymX.Domain.Entities.Finance;
using MediatR;

namespace GymX.Application.Modules.POS.Commands.PayDayTicket;

public record PayDayTicketCommand(Guid Id, string PaymentMethod = PaymentMethodType.VietQr)
    : IRequest<Result<DayTicketPaymentResultDto>>;

public class PayDayTicketCommandHandler(
    IDayTicketRepository dayTicketRepository,
    IInvoiceRepository invoiceRepository,
    IMemberRepository memberRepository,
    IPaymentService paymentService,
    ICurrentUserService currentUserService,
    INotificationService notificationService,
    IUnitOfWork unitOfWork,
    ISender sender) : IRequestHandler<PayDayTicketCommand, Result<DayTicketPaymentResultDto>>
{
    public async Task<Result<DayTicketPaymentResultDto>> Handle(
        PayDayTicketCommand request,
        CancellationToken cancellationToken)
    {
        if (!PaymentGatewayHelper.IsSupportedPaymentMethod(request.PaymentMethod))
        {
            return Result.Failure<DayTicketPaymentResultDto>(
                Error.Validation("Payment.InvalidMethod", "Phương thức thanh toán không hợp lệ."));
        }

        var ticket = await dayTicketRepository.GetByIdAsync(request.Id, cancellationToken);
        if (ticket is null)
        {
            return Result.Failure<DayTicketPaymentResultDto>(
                Error.NotFound("DayTicket.NotFound", "Không tìm thấy vé ngày."));
        }

        if (ticket.Status != TicketStatus.PendingPayment)
        {
            return Result.Failure<DayTicketPaymentResultDto>(
                Error.Conflict("DayTicket.NotPendingPayment", "Vé này không ở trạng thái chờ thanh toán."));
        }

        if (!ticket.InvoiceId.HasValue)
        {
            return Result.Failure<DayTicketPaymentResultDto>(
                Error.Validation("Invoice.NotFound", "Không tìm thấy hóa đơn gắn với vé ngày này."));
        }

        var invoice = await invoiceRepository.GetByIdAsync(ticket.InvoiceId.Value, cancellationToken);
        if (invoice is null || invoice.Status != InvoiceStatus.Pending)
        {
            return Result.Failure<DayTicketPaymentResultDto>(
                Error.Conflict("Invoice.AlreadyProcessed", "Hóa đơn không ở trạng thái chờ thanh toán."));
        }

        var pendingTickets = (await dayTicketRepository.GetByInvoiceIdAsync(invoice.Id, cancellationToken))
            .Where(t => t.Status == TicketStatus.PendingPayment)
            .ToList();
        if (pendingTickets.Count == 0)
        {
            pendingTickets.Add(ticket);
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
                        string.Equals(statusResult.Value, "PAID", StringComparison.OrdinalIgnoreCase))
                    {
                        await sender.Send(new HandlePaymentWebhookCommand(previousOrderCode, true), cancellationToken);
                        return Result.Failure<DayTicketPaymentResultDto>(
                            Error.Conflict(
                                "Payment.AlreadyPaidOnGateway",
                                "Giao dịch VietQR trước đó đã được thanh toán trên cổng thanh toán. Hệ thống đã đồng bộ lại trạng thái."));
                    }

                    await paymentService.CancelPaymentAsync(previousOrderCode, cancellationToken);
                }
                catch
                {
                    // Ignore gateway cancel failures if old QR link expired
                }
            }

            previousPayment.Cancel();
            cancelledAnyPendingPayment = true;
        }

        var currentUserId = Guid.TryParse(currentUserService.UserId, out var uid) ? uid : (Guid?)null;
        var normalizedMethod = PaymentGatewayHelper.NormalizePaymentMethod(request.PaymentMethod);
        var isOnlineGateway = PaymentGatewayHelper.IsOnlineGateway(request.PaymentMethod);

        if (isOnlineGateway)
        {
            string? buyerEmail = null;
            if (ticket.MemberId.HasValue)
            {
                var member = await memberRepository.GetMemberDetailByIdAsync(ticket.MemberId.Value, cancellationToken);
                buyerEmail = member?.Email;
            }

            var orderCode = OrderCodeGenerator.NextOrderCode();
            var gatewayResult = await paymentService.CreatePaymentLinkAsync(
                new CreatePaymentRequest(
                    OrderCode: orderCode,
                    Amount: invoice.TotalAmount,
                    Description: $"POS {invoice.InvoiceNumber}",
                    BuyerName: invoice.CustomerName ?? ticket.GuestName ?? "Khach le",
                    BuyerEmail: buyerEmail,
                    BuyerPhone: invoice.CustomerPhone ?? ticket.GuestPhone),
                cancellationToken);

            if (!gatewayResult.IsSuccess)
            {
                if (cancelledAnyPendingPayment)
                {
                    await unitOfWork.SaveChangesAsync(cancellationToken);
                }
                return Result.Failure<DayTicketPaymentResultDto>(gatewayResult.Error);
            }

            var payloadJson = !string.IsNullOrWhiteSpace(preservedPayload)
                ? preservedPayload
                : JsonSerializer.Serialize(new PosPaymentPayload(pendingTickets.Select(t => t.Id).ToList()));

            var newPayment = Payment.Create(
                invoice.Id,
                normalizedMethod,
                invoice.TotalAmount,
                orderCode.ToString(),
                currentUserId,
                payloadJson,
                gatewayResult.Value.ExpiresAt);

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
                PaymentInfo = PaymentGatewayHelper.ToInfoDto(gatewayResult.Value, invoice, invoice.TotalAmount)
            });
        }

        var nowUtc = DateTime.UtcNow;
        invoice.MarkAsPaid();
        var cashPayment = Payment.CreateSuccess(
            invoice.Id,
            normalizedMethod,
            invoice.TotalAmount,
            nowUtc,
            $"PAY-{invoice.InvoiceNumber}",
            currentUserId);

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
}
