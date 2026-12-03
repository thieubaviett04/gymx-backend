using System.Text.Json;
using GymX.Application.Common.Interfaces;
using GymX.Application.Common.Interfaces.Repositories;
using GymX.Application.Modules.Payments.DTOs;
using GymX.Domain.Common.Models;
using GymX.Domain.Constants;
using GymX.Domain.Constants.Finance;
using GymX.Domain.Constants.Members;
using GymX.Domain.Entities.Finance;
using GymX.Domain.Entities.Members;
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
    ILogger<HandlePaymentWebhookCommandHandler> logger,
    IGenericRepository<MemberPackageFreezeHistory>? freezeHistoryRepository = null,
    IGenericRepository<MemberPackageRenewalHistory>? renewalHistoryRepository = null,
    IGenericRepository<MemberPackageTransferHistory>? transferHistoryRepository = null) : IRequestHandler<HandlePaymentWebhookCommand, Result<bool>>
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
                if (payment.Payload.Contains("FreezeTicketId", StringComparison.Ordinal))
                {
                    var freezePayload = JsonSerializer.Deserialize<PackageFreezePaymentPayload>(payment.Payload);
                    if (freezePayload is not null && freezeHistoryRepository is not null)
                    {
                        var freezeTicket = await freezeHistoryRepository.GetByIdAsync(freezePayload.FreezeTicketId, cancellationToken);
                        if (freezeTicket is not null && freezeTicket.Status == FreezeTicketStatus.PendingPayment)
                        {
                            var extDays = freezePayload.ActivateImmediately ? freezeTicket.FreezeDays : 0;
                            var targetStatus = freezePayload.ActivateImmediately
                                ? FreezeTicketStatus.Active
                                : FreezeTicketStatus.Scheduled;
                            freezeTicket.MarkActive(invoice.TotalAmount, extDays, targetStatus);
                            if (freezePayload.ActivateImmediately)
                            {
                                memberPackage.Suspend(
                                    freezeTicket.ResumeDate,
                                    freezeTicket.Reason,
                                    freezeTicket.FreezeStartDate,
                                    freezeTicket.TotalAmount,
                                    freezeTicket.TicketCode,
                                    freezeTicket.Note);
                                memberPackage.AdjustDatesForFreeze(extDays);
                                memberPackageRepository.Update(memberPackage);
                            }
                        }
                    }
                    return;
                }

                var renewalPayload = JsonSerializer.Deserialize<PackageRenewalPaymentPayload>(payment.Payload);
                if (renewalPayload is not null)
                {
                    memberPackage.Renew(renewalPayload.NewEndDate, renewalPayload.AdditionalSessions, renewalPayload.Price);
                    memberPackageRepository.Update(memberPackage);
                }
                if (renewalHistoryRepository is not null)
                {
                    var pendingRenewals = (await renewalHistoryRepository.GetAllAsync(cancellationToken))
                        .Where(r => r.InvoiceId == invoice.Id && r.Status == RenewalTicketStatus.PendingPayment)
                        .ToList();
                    foreach (var renewalTicket in pendingRenewals)
                    {
                        renewalTicket.MarkActive(invoice.TotalAmount);
                    }
                }
                return;
            }

            if (invoice.ReferenceType == InvoiceReferenceType.PackageTransfer && transferHistoryRepository is not null)
            {
                var pendingTransfers = (await transferHistoryRepository.GetAllAsync(cancellationToken))
                    .Where(t => t.InvoiceId == invoice.Id && t.Status == TransferTicketStatus.PendingPayment)
                    .ToList();
                foreach (var transferTicket in pendingTransfers)
                {
                    transferTicket.MarkApproved(invoice.TotalAmount, autoApproved: true);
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
        if (IsPackageReferenceType(invoice.ReferenceType))
        {
            if (!string.IsNullOrWhiteSpace(payment?.Payload) &&
                payment.Payload.Contains("FreezeTicketId", StringComparison.Ordinal))
            {
                var freezePayload = JsonSerializer.Deserialize<PackageFreezePaymentPayload>(payment.Payload);
                if (freezePayload is not null && freezeHistoryRepository is not null)
                {
                    var freezeTicket = await freezeHistoryRepository.GetByIdAsync(freezePayload.FreezeTicketId, cancellationToken);
                    if (freezeTicket is not null && freezeTicket.Status == FreezeTicketStatus.PendingPayment)
                    {
                        freezeTicket.Cancel("Thanh toán VietQR đã bị hủy hoặc hết hạn");
                    }
                }
            }

            if (freezeHistoryRepository is not null)
            {
                var pendingFreezes = (await freezeHistoryRepository.GetAllAsync(cancellationToken))
                    .Where(f => f.InvoiceId == invoice.Id && f.Status == FreezeTicketStatus.PendingPayment)
                    .ToList();
                foreach (var freezeTicket in pendingFreezes)
                {
                    freezeTicket.Cancel("Thanh toán VietQR đã bị hủy hoặc hết hạn");
                }
            }

            if (renewalHistoryRepository is not null)
            {
                var pendingRenewals = (await renewalHistoryRepository.GetAllAsync(cancellationToken))
                    .Where(r => r.InvoiceId == invoice.Id && r.Status == RenewalTicketStatus.PendingPayment)
                    .ToList();
                foreach (var renewalTicket in pendingRenewals)
                {
                    renewalTicket.Cancel("Thanh toán VietQR đã bị hủy hoặc hết hạn");
                }
            }

            if (transferHistoryRepository is not null)
            {
                var pendingTransfers = (await transferHistoryRepository.GetAllAsync(cancellationToken))
                    .Where(t => t.InvoiceId == invoice.Id && t.Status == TransferTicketStatus.PendingPayment)
                    .ToList();
                foreach (var transferTicket in pendingTransfers)
                {
                    transferTicket.Cancel("Thanh toán VietQR đã bị hủy hoặc hết hạn");
                }
            }
            return;
        }

        await UpdatePendingDayTicketsAsync(invoice, payment, activate: false, cancellationToken);
    }

    private static bool IsPackageReferenceType(string referenceType)
        => referenceType == InvoiceReferenceType.Package
           || referenceType == InvoiceReferenceType.PtSession
           || referenceType == InvoiceReferenceType.PackageRenewal
           || referenceType == InvoiceReferenceType.PackageFreeze
           || referenceType == InvoiceReferenceType.PackageTransfer;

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
