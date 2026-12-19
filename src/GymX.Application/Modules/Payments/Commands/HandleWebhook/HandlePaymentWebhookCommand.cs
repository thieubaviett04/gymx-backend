using System.Text.Json;
using GymX.Application.Common.Utilities;
using GymX.Application.Common.Interfaces;
using GymX.Application.Common.Interfaces.Repositories;
using GymX.Application.Modules.Payments.DTOs;
using GymX.Domain.Common.Models;
using GymX.Domain.Constants;
using GymX.Domain.Constants.Finance;
using GymX.Domain.Constants.Contracts;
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
    INotificationService notificationService,
    ILogger<HandlePaymentWebhookCommandHandler> logger,
    IContractTicketLifecycleService? contractTicketLifecycleService = null,
    IContractFreezeRepository? freezeHistoryRepository = null,
    IContractRenewalRepository? renewalHistoryRepository = null,
    IContractTransferRepository? transferHistoryRepository = null,
    IContractCancellationRepository? cancellationHistoryRepository = null) : IRequestHandler<HandlePaymentWebhookCommand, Result<bool>>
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

        if (invoice.Status == InvoiceStatus.Cancelled)
        {
            return Result<bool>.Success(true);
        }

        if (!request.Success && payment?.Status == PaymentTransactionStatus.Cancelled)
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
                payment?.Cancel();
                if (!ShouldPreservePendingOrderOnGatewayCancel(invoice.ReferenceType))
                {
                    invoice.Cancel();
                    await CancelOrderItemsAsync(invoice, payment, cancellationToken);
                }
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
            var paymentContent = $"Hệ thống đã xác nhận thanh toán chuyển khoản VietQR {NotificationFormatter.Currency(invoice.TotalAmount)} cho hóa đơn {invoice.InvoiceNumber} (Mã GD: {request.OrderCode}).";
            await notificationService.SendToAdminsAsync(
                "Thanh toán VietQR thành công",
                paymentContent,
                NotificationType.Payment,
                cancellationToken);
            await notificationService.SendToDeskReceptionistsAsync(
                "Thanh toán VietQR thành công",
                paymentContent,
                NotificationType.Payment,
                cancellationToken);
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
                        if (freezeTicket is not null && freezeTicket.Status == FreezeTicketStatus.PendingPayment && contractTicketLifecycleService is not null)
                        {
                            contractTicketLifecycleService.ActivateFreezeTicket(
                                freezeTicket,
                                memberPackage,
                                invoice.TotalAmount,
                                freezePayload.ActivateImmediately);
                        }
                    }
                    return;
                }

                var renewalPayload = JsonSerializer.Deserialize<PackageRenewalPaymentPayload>(payment.Payload);
                if (renewalHistoryRepository is not null)
                {
                    var pendingRenewals = await renewalHistoryRepository.GetPendingByInvoiceIdAsync(
                        invoice.Id,
                        cancellationToken);
                    foreach (var renewalTicket in pendingRenewals)
                    {
                        contractTicketLifecycleService?.ActivateRenewalTicket(
                            renewalTicket,
                            memberPackage,
                            invoice.TotalAmount,
                            renewalPayload);
                    }
                }
                else if (renewalPayload is not null)
                {
                    memberPackage.Renew(renewalPayload.NewEndDate, renewalPayload.AdditionalSessions, renewalPayload.Price);
                    memberPackageRepository.Update(memberPackage);
                }
                return;
            }

            if (invoice.ReferenceType == InvoiceReferenceType.PackageTransfer && transferHistoryRepository is not null)
            {
                var pendingTransfers = await transferHistoryRepository.GetPendingByInvoiceIdAsync(
                    invoice.Id,
                    cancellationToken);
                foreach (var transferTicket in pendingTransfers)
                {
                    if (contractTicketLifecycleService is not null)
                    {
                        await contractTicketLifecycleService.MaterializeOrActivateTransferTicketAsync(
                            transferTicket,
                            memberPackage,
                            invoice.TotalAmount,
                            transferTicket.SalesEmployeeId,
                            "PayOS Webhook",
                            cancellationToken);
                    }
                }
                return;
            }

            if (invoice.ReferenceType == InvoiceReferenceType.PackageCancellation && cancellationHistoryRepository is not null)
            {
                var pendingCancellations = await cancellationHistoryRepository.GetPendingByInvoiceIdAsync(
                    invoice.Id,
                    cancellationToken);
                foreach (var cancellationTicket in pendingCancellations)
                {
                    if (contractTicketLifecycleService is not null)
                    {
                        await contractTicketLifecycleService.ActivateCancellationTicketAsync(
                            cancellationTicket,
                            memberPackage,
                            invoice.TotalAmount,
                            PaymentMethodType.VietQr,
                            "PayOS Webhook",
                            cancellationToken);
                    }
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
        await UpdatePendingDayTicketsAsync(invoice, payment, activate: false, cancellationToken);
    }

    private static bool IsPackageReferenceType(string referenceType)
        => referenceType == InvoiceReferenceType.Package
           || referenceType == InvoiceReferenceType.PtSession
           || referenceType == InvoiceReferenceType.PackageRenewal
           || referenceType == InvoiceReferenceType.PackageFreeze
           || referenceType == InvoiceReferenceType.PackageTransfer
           || referenceType == InvoiceReferenceType.PackageCancellation;

    private static bool ShouldPreservePendingOrderOnGatewayCancel(string referenceType)
        => IsPackageReferenceType(referenceType)
           || referenceType == InvoiceReferenceType.DayTicket;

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
