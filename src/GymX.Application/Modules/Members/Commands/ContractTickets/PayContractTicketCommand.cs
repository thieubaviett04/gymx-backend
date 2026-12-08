using System.Text.Json;
using GymX.Application.Common.Helpers;
using GymX.Application.Common.Interfaces;
using GymX.Application.Common.Interfaces.Repositories;
using GymX.Application.Modules.Payments.Commands.HandleWebhook;
using GymX.Application.Modules.Payments.DTOs;
using GymX.Domain.Common.Models;
using GymX.Domain.Constants;
using GymX.Domain.Constants.Finance;
using GymX.Domain.Constants.Members;
using GymX.Domain.Entities.Finance;
using GymX.Domain.Entities.Members;
using MediatR;

namespace GymX.Application.Modules.Members.Commands.ContractTickets;

public static class ContractTicketTypes
{
    public const string Renewal = "RENEWAL";
    public const string Freeze = "FREEZE";
    public const string Transfer = "TRANSFER";
}

public class TicketPaymentResultDto
{
    public Guid TicketId { get; set; }
    public string TicketType { get; set; } = string.Empty;
    public string TicketCode { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public PaymentGatewayInfoDto? PaymentInfo { get; set; }
}

public record PayContractTicketCommand(
    string TicketType,
    Guid TicketId,
    string PaymentMethod = PaymentMethodType.Cash,
    decimal? PaidAmount = null) : IRequest<Result<TicketPaymentResultDto>>;

public class PayContractTicketCommandHandler(
    IMemberRepository memberRepository,
    IMemberPackageRepository memberPackageRepository,
    IGenericRepository<MemberPackageRenewalHistory> renewalRepository,
    IGenericRepository<MemberPackageFreezeHistory> freezeRepository,
    IGenericRepository<MemberPackageTransferHistory> transferRepository,
    IInvoiceRepository invoiceRepository,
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
            return Result.Failure<TicketPaymentResultDto>(
                Error.Validation("ContractTicket.InvalidType", "Loại phiếu nghiệp vụ không hợp lệ."));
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
                    return Result.Failure<TicketPaymentResultDto>(Error.NotFound("RenewalTicket.NotFound", "Không tìm thấy phiếu gia hạn."));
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
                    return Result.Failure<TicketPaymentResultDto>(Error.NotFound("FreezeTicket.NotFound", "Không tìm thấy phiếu bảo lưu."));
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
                    return Result.Failure<TicketPaymentResultDto>(Error.NotFound("TransferTicket.NotFound", "Không tìm thấy phiếu sang nhượng."));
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

        if (currentStatus != "PENDING_PAYMENT")
        {
            return Result.Failure<TicketPaymentResultDto>(
                Error.Conflict("ContractTicket.NotPendingPayment", "Chỉ có thể thanh toán phiếu đang ở trạng thái chờ thanh toán."));
        }

        if (totalAmount <= 0m || !invoiceId.HasValue)
        {
            return Result.Failure<TicketPaymentResultDto>(
                Error.Validation("ContractTicket.NoPendingInvoice", "Phiếu này không có hóa đơn chờ thanh toán."));
        }

        var invoice = await invoiceRepository.GetByIdAsync(invoiceId.Value, cancellationToken);
        if (invoice is null || invoice.Status != InvoiceStatus.Pending)
        {
            return Result.Failure<TicketPaymentResultDto>(
                Error.Conflict("Invoice.NotPending", "Hóa đơn của phiếu không ở trạng thái chờ thanh toán."));
        }

        var memberPackage = await memberPackageRepository.GetByIdAsync(targetPackageId, cancellationToken);
        if (memberPackage is null)
        {
            return Result.Failure<TicketPaymentResultDto>(
                Error.NotFound("MemberPackage.NotFound", "Không tìm thấy hợp đồng liên quan đến phiếu."));
        }

        if (normalizedType == ContractTicketTypes.Transfer &&
            transferTicket is not null &&
            !transferTicket.TargetMemberPackageId.HasValue &&
            memberPackage.Status != MemberPackageStatus.Active)
        {
            return Result.Failure<TicketPaymentResultDto>(
                Error.Conflict("MemberPackage.NotActive", "Hợp đồng gốc không còn hiệu lực để hoàn tất sang nhượng."));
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
                        return Result.Failure<TicketPaymentResultDto>(
                            Error.Conflict(
                                "Payment.AlreadyPaidOnGateway",
                                "Giao dịch VietQR trước đó đã được thanh toán trên cổng thanh toán. Hệ thống đã đồng bộ lại trạng thái."));
                    }

                    await paymentService.CancelPaymentAsync(previousOrderCode, cancellationToken);
                }
                catch
                {
                    // Ignore gateway cancel failures when an old dynamic QR link has already expired
                }
            }

            previousPayment.Cancel();
            cancelledAnyPendingPayment = true;
        }

        var currentUserId = Guid.TryParse(currentUserService.UserId, out var uid) ? uid : (Guid?)null;
        var isOnlineGateway = PaymentGatewayHelper.IsOnlineGateway(command.PaymentMethod);
        PaymentGatewayInfoDto? paymentInfo = null;
        Payment newPayment;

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

            newPayment = Payment.Create(
                invoice.Id,
                PaymentMethodType.VietQr,
                invoice.TotalAmount,
                orderCode.ToString(),
                currentUserId,
                preservedPayload,
                gatewayResult.Value.ExpiresAt);

            paymentInfo = PaymentGatewayHelper.ToInfoDto(gatewayResult.Value, invoice, invoice.TotalAmount);

            await unitOfWork.ExecuteInTransactionAsync(async () =>
            {
                await invoiceRepository.AddPaymentAsync(newPayment, cancellationToken);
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
        newPayment = Payment.CreateSuccess(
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
                ContractTicketActivationHelper.ActivateRenewalTicket(
                    renewalTicket,
                    memberPackage,
                    invoice.TotalAmount,
                    renewalPayload,
                    memberPackageRepository);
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
                ContractTicketActivationHelper.ActivateFreezeTicket(
                    freezeTicket,
                    memberPackage,
                    invoice.TotalAmount,
                    activateFreezeNow,
                    memberPackageRepository);
                currentStatus = freezeTicket.Status;
                break;

            case ContractTicketTypes.Transfer when transferTicket is not null:
                var materialized = await ContractTicketActivationHelper.MaterializeOrActivateTransferTicketAsync(
                    transferTicket,
                    memberPackage,
                    invoice.TotalAmount,
                    freezeRepository,
                    memberPackageRepository,
                    currentUserId,
                    currentUserService.Email ?? "System",
                    cancellationToken);
                if (!materialized)
                {
                    return Result.Failure<TicketPaymentResultDto>(
                        Error.Conflict("MemberPackage.NotActive", "Hợp đồng gốc không còn hiệu lực để hoàn tất sang nhượng."));
                }
                currentStatus = transferTicket.Status;
                break;
        }

        await unitOfWork.ExecuteInTransactionAsync(async () =>
        {
            await invoiceRepository.AddPaymentAsync(newPayment, cancellationToken);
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
