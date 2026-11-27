using System.Text.Json;
using GymX.Application.Common.Interfaces;
using GymX.Application.Common.Interfaces.Repositories;
using GymX.Application.Modules.Payments.DTOs;
using GymX.Domain.Common.Models;
using GymX.Domain.Constants;
using GymX.Domain.Constants.Finance;
using GymX.Domain.Entities.Finance;
using MediatR;
using Microsoft.Extensions.Logging;

namespace GymX.Application.Modules.Payments.Commands.HandleWebhook;

public record HandlePaymentWebhookCommand(
    long OrderCode,
    bool Success) : IRequest<Result<bool>>;

public class HandlePaymentWebhookCommandHandler(
    IInvoiceRepository invoiceRepository,
    IMemberPackageRepository memberPackageRepository,
    IDayTicketRepository dayTicketRepository,
    IUnitOfWork unitOfWork,
    IPaymentNotifier paymentNotifier,
    ILogger<HandlePaymentWebhookCommandHandler> logger) : IRequestHandler<HandlePaymentWebhookCommand, Result<bool>>
{
    public async Task<Result<bool>> Handle(HandlePaymentWebhookCommand request, CancellationToken cancellationToken)
    {
        var orderCodeText = request.OrderCode.ToString();
        var payment = await invoiceRepository.GetPaymentByGatewayRefAsync(orderCodeText, cancellationToken);
        var invoice = payment is not null
            ? await invoiceRepository.GetByIdAsync(payment.InvoiceId, cancellationToken)
            : await invoiceRepository.GetByInvoiceNumberAsync(orderCodeText, cancellationToken);

        if (invoice is null)
        {
            logger.LogWarning("Webhook nhận được OrderCode {OrderCode} không tồn tại.", request.OrderCode);
            return Result<bool>.Failure(Error.NotFound("Invoice.NotFound", "Không tìm thấy hoá đơn."));
        }

        payment ??= await invoiceRepository.GetPaymentByInvoiceIdAsync(invoice.Id, cancellationToken);

        if (invoice.Status == InvoiceStatus.Paid)
        {
            return Result<bool>.Success(true);
        }

        if (invoice.Status == InvoiceStatus.Cancelled && !request.Success)
        {
            return Result<bool>.Success(true);
        }

        await unitOfWork.ExecuteInTransactionAsync(async () =>
        {
            if (request.Success)
            {
                invoice.MarkAsPaid();
                payment?.MarkAsSuccess();
                await ActivateOrderItemsAsync(invoice, payment, cancellationToken);
            }
            else
            {
                invoice.Cancel();
                payment?.Cancel();
                await CancelOrderItemsAsync(invoice, payment, cancellationToken);
            }

            await invoiceRepository.UpdateAsync(invoice, cancellationToken);
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }, cancellationToken);

        var notificationPayload = new PaymentNotificationPayload(
            OrderCode: request.OrderCode,
            InvoiceId: invoice.Id,
            InvoiceNumber: invoice.InvoiceNumber,
            Status: invoice.Status,
            ReferenceType: invoice.ReferenceType,
            ReferenceId: invoice.ReferenceId,
            Amount: invoice.TotalAmount,
            PaidAt: invoice.PaidAt);

        if (request.Success)
        {
            await paymentNotifier.NotifyPaymentSuccessAsync(request.OrderCode, notificationPayload, cancellationToken);
        }
        else
        {
            await paymentNotifier.NotifyPaymentCancelledAsync(request.OrderCode, notificationPayload, cancellationToken);
        }

        return Result<bool>.Success(true);
    }

    private async Task ActivateOrderItemsAsync(Invoice invoice, Payment? payment, CancellationToken cancellationToken)
    {
        if (IsPackageReferenceType(invoice.ReferenceType))
        {
            var memberPackage = await memberPackageRepository.GetByIdAsync(invoice.ReferenceId, cancellationToken);
            if (memberPackage is null)
            {
                return;
            }

            if (!string.IsNullOrWhiteSpace(payment?.Payload))
            {
                var renewalPayload = JsonSerializer.Deserialize<PackageRenewalPaymentPayload>(payment.Payload);
                if (renewalPayload is not null)
                {
                    memberPackage.Renew(renewalPayload.NewEndDate, renewalPayload.AdditionalSessions, renewalPayload.Price);
                    memberPackageRepository.Update(memberPackage);
                }
                return;
            }

            if (memberPackage.Status == MemberPackageStatus.PendingPayment)
            {
                memberPackage.Activate();
                memberPackageRepository.Update(memberPackage);
            }
            return;
        }

        await UpdatePendingDayTicketsAsync(invoice, payment, activate: true, cancellationToken);
    }

    private async Task CancelOrderItemsAsync(Invoice invoice, Payment? payment, CancellationToken cancellationToken)
    {
        if (IsPackageReferenceType(invoice.ReferenceType) && string.IsNullOrWhiteSpace(payment?.Payload))
        {
            var memberPackage = await memberPackageRepository.GetByIdAsync(invoice.ReferenceId, cancellationToken);
            if (memberPackage is not null && memberPackage.Status == MemberPackageStatus.PendingPayment)
            {
                memberPackage.Cancel();
                memberPackageRepository.Update(memberPackage);
            }
            return;
        }

        await UpdatePendingDayTicketsAsync(invoice, payment, activate: false, cancellationToken);
    }

    private static bool IsPackageReferenceType(string referenceType)
        => referenceType == InvoiceReferenceType.Package || referenceType == InvoiceReferenceType.PtSession;

    private async Task UpdatePendingDayTicketsAsync(
        Invoice invoice,
        Payment? payment,
        bool activate,
        CancellationToken cancellationToken)
    {
        var isPosOrder = invoice.ReferenceType == InvoiceReferenceType.DayTicket
            || invoice.ReferenceType == InvoiceReferenceType.General;

        if (!isPosOrder || string.IsNullOrWhiteSpace(payment?.Payload))
        {
            return;
        }

        var posPayload = JsonSerializer.Deserialize<PosPaymentPayload>(payment.Payload);
        if (posPayload is not { DayTicketIds.Count: > 0 })
        {
            return;
        }

        var tickets = await dayTicketRepository.GetByIdsAsync(posPayload.DayTicketIds, cancellationToken);
        foreach (var ticket in tickets)
        {
            if (ticket.Status != TicketStatus.PendingPayment)
            {
                continue;
            }

            if (activate)
            {
                ticket.Activate();
            }
            else
            {
                ticket.Cancel();
            }

            dayTicketRepository.Update(ticket);
        }
    }
}
