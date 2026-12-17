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

namespace GymX.Application.Modules.ContractCancellations.Commands.PayCancellationTicket;

public sealed class PayCancellationTicketCommandHandler(
    IMemberRepository memberRepository,
    IMemberPackageRepository memberPackageRepository,
    IContractCancellationRepository cancellationRepository,
    IInvoiceRepository invoiceRepository,
    IContractTicketLifecycleService lifecycleService,
    IPaymentService paymentService,
    ICurrentUserService currentUserService,
    INotificationService notificationService,
    IUnitOfWork unitOfWork,
    IDateTimeProvider dateTimeProvider,
    ISender sender,
    ILogger<PayCancellationTicketCommandHandler> logger)
    : IRequestHandler<PayCancellationTicketCommand, Result<TicketPaymentResultDto>>
{
    public async Task<Result<TicketPaymentResultDto>> Handle(
        PayCancellationTicketCommand command,
        CancellationToken cancellationToken)
    {
        var ticket = await cancellationRepository.GetByIdAsync(command.TicketId, cancellationToken);
        if (ticket is null || ticket.Status == CancellationTicketStatus.Deleted)
            return Result.Failure<TicketPaymentResultDto>(ContractTicketErrors.CancellationNotFound);

        if (ticket.Status != CancellationTicketStatus.PendingPayment)
            return Result.Failure<TicketPaymentResultDto>(ContractTicketErrors.NotPendingPayment);

        if (!ticket.InvoiceId.HasValue || ticket.NetCollectableFee <= 0m)
            return Result.Failure<TicketPaymentResultDto>(ContractTicketErrors.NoPendingInvoice);

        var memberPackage = await memberPackageRepository.GetByIdAsync(ticket.MemberPackageId, cancellationToken);
        if (memberPackage is null)
            return Result.Failure<TicketPaymentResultDto>(MemberPackageErrors.NotFound);

        var invoice = await invoiceRepository.GetByIdAsync(ticket.InvoiceId.Value, cancellationToken);
        if (invoice is null || invoice.Status != InvoiceStatus.Pending)
            return Result.Failure<TicketPaymentResultDto>(InvoiceErrors.NotPending);

        var existingPayments = await invoiceRepository.GetPaymentsByInvoiceIdAsync(invoice.Id, cancellationToken);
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
                    $"Phi huy {ticket.TicketCode}",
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
                null,
                gatewayResult.Value.ExpiresAt);

            await unitOfWork.ExecuteInTransactionAsync(async () =>
            {
                await invoiceRepository.AddPaymentAsync(gatewayPayment, cancellationToken);
                await unitOfWork.SaveChangesAsync(cancellationToken);
            }, cancellationToken);

            return Result.Success(new TicketPaymentResultDto
            {
                TicketId = ticket.Id,
                TicketType = ContractTicketTypes.Cancellation,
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

        await lifecycleService.ActivateCancellationTicketAsync(
            ticket,
            memberPackage,
            invoice.TotalAmount,
            PaymentMethodType.Cash,
            currentUserService.Email ?? ticket.CreatedByName,
            cancellationToken);

        await unitOfWork.ExecuteInTransactionAsync(async () =>
        {
            await invoiceRepository.UpdateAsync(invoice, cancellationToken);
            await invoiceRepository.AddPaymentAsync(cashPayment, cancellationToken);
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }, cancellationToken);

        await notificationService.NotifyActivityAsync(
            "Thanh toán phiếu nghiệp vụ",
            $"đã thu {NotificationFormatter.Currency(invoice.TotalAmount)} cho phiếu {NotificationFormatter.TicketType(ContractTicketTypes.Cancellation)} {ticket.TicketCode} (HĐ {invoice.InvoiceNumber}).",
            NotificationType.Payment,
            cancellationToken: cancellationToken);

        return Result.Success(new TicketPaymentResultDto
        {
            TicketId = ticket.Id,
            TicketType = ContractTicketTypes.Cancellation,
            TicketCode = ticket.TicketCode,
            Status = ticket.Status,
            PaymentInfo = null
        });
    }
}
