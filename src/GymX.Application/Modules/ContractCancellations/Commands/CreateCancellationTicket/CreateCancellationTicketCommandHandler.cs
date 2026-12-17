using GymX.Application.Common.Interfaces;
using GymX.Application.Common.Interfaces.Repositories;
using GymX.Application.Common.Utilities;
using GymX.Application.Modules.ContractCancellations.DTOs.Response;
using GymX.Application.Modules.Payments.DTOs;
using GymX.Domain.Common.Models;
using GymX.Domain.Constants;
using GymX.Domain.Constants.Contracts;
using GymX.Domain.Constants.Finance;
using GymX.Domain.Entities.Finance;
using GymX.Domain.Entities.Members;
using GymX.Domain.Errors;
using MediatR;

namespace GymX.Application.Modules.ContractCancellations.Commands.CreateCancellationTicket;

public sealed class CreateCancellationTicketCommandHandler(
    IMemberRepository memberRepository,
    IMemberPackageRepository memberPackageRepository,
    IContractCancellationRepository cancellationRepository,
    IInvoiceRepository invoiceRepository,
    IExpenseRepository expenseRepository,
    IContractTicketLifecycleService lifecycleService,
    ICurrentUserService currentUserService,
    INotificationService notificationService,
    IUnitOfWork unitOfWork,
    IEmployeeRepository? employeeRepository = null,
    IDateTimeProvider? dateTimeProvider = null,
    IPaymentService? paymentService = null)
    : IRequestHandler<CreateCancellationTicketCommand, Result<CancellationTicketDetailDto>>
{
    public async Task<Result<CancellationTicketDetailDto>> Handle(
        CreateCancellationTicketCommand command,
        CancellationToken cancellationToken)
    {
        var memberPackage = await memberPackageRepository.GetByIdAndMemberIdAsync(command.PackageId, command.MemberId, cancellationToken);
        if (memberPackage is null)
            return Result.Failure<CancellationTicketDetailDto>(MemberPackageErrors.NotFound);

        if (memberPackage.Status is MemberPackageStatus.Cancelled or MemberPackageStatus.TransferredOut or MemberPackageStatus.Locked)
            return Result.Failure<CancellationTicketDetailDto>(ContractTicketErrors.CannotCancelTerminalPackage);

        if (command.CancelFee < 0 || command.RefundAmount < 0)
            return Result.Failure<CancellationTicketDetailDto>(ContractTicketErrors.CancellationInvalidAmount);

        if (memberPackage.Status == MemberPackageStatus.PendingSignature && (command.CancelFee > 0m || command.RefundAmount > 0m))
            return Result.Failure<CancellationTicketDetailDto>(ContractTicketErrors.CancellationPendingSignatureFeeNotAllowed);

        var totalPaid = await invoiceRepository.GetPaidCoreAmountByPackageIdAsync(memberPackage.Id, cancellationToken);
        var maxRefundable = MemberPackageCancellationHistory.CalculateMaxRefundable(totalPaid, command.CancelFee);
        if (totalPaid > 0m && command.RefundAmount > maxRefundable)
            return Result.Failure<CancellationTicketDetailDto>(ContractTicketErrors.CancellationRefundExceedsNetPaid(maxRefundable));

        var nowUtc = dateTimeProvider?.UtcNow ?? DateTime.UtcNow;
        var todayVn = dateTimeProvider?.TodayVietnam ?? DateOnly.FromDateTime(nowUtc.AddHours(7));
        var cancelDate = command.CancelDate ?? todayVn;
        if (cancelDate < todayVn)
            return Result.Failure<CancellationTicketDetailDto>(MemberPackageErrors.PastCancelDateNotAllowed);

        var actor = await ResolveActorAsync(command.SalesEmployeeId, cancellationToken);
        if (actor is null)
            return Result.Failure<CancellationTicketDetailDto>(EmployeeErrors.PerformerNotFound);

        var (effectiveSalesUserId, currentUserName) = actor.Value;
        var usedValue = memberPackage.CalculateUsedValue(cancelDate);
        var netCollectableFee = MemberPackageCancellationHistory.CalculateNetCollectableFee(
            totalPaid, usedValue, command.CancelFee, command.RefundAmount);

        if (netCollectableFee > 0m && await cancellationRepository.HasPendingByPackageIdAsync(memberPackage.Id, cancellationToken))
            return Result.Failure<CancellationTicketDetailDto>(ContractTicketErrors.CancellationPendingAlreadyExists);

        var ticketCode = string.IsNullOrWhiteSpace(command.TicketCode)
            ? await cancellationRepository.GenerateNextCancellationTicketCodeAsync(todayVn, cancellationToken)
            : command.TicketCode.Trim();

        Expense? refundExpense = null;
        if (command.RefundAmount > 0m)
        {
            var expenseCode = await expenseRepository.GenerateNextExpenseCodeAsync(todayVn, cancellationToken);
            refundExpense = Expense.Create(
                expenseCode,
                ExpenseCategory.Other,
                command.RefundAmount,
                command.RefundDate ?? cancelDate,
                $"Hoàn tiền hủy hợp đồng {memberPackage.ContractNumber ?? memberPackage.Id.ToString()[..8]} - Phiếu {ticketCode}",
                effectiveSalesUserId ?? Guid.Empty);
        }

        var feeOutcome = await PrepareCollectableFeeAsync(
            memberPackage, ticketCode, netCollectableFee, command.PaymentMethod,
            nowUtc, todayVn, effectiveSalesUserId, cancellationToken);
        if (!feeOutcome.IsSuccess)
            return Result.Failure<CancellationTicketDetailDto>(feeOutcome.Error);

        var (cancelFeeInvoice, cancelFeePayment, paymentInfo, ticketStatus, paidAmount, recordedMethod) = feeOutcome.Value;
        var ticket = MemberPackageCancellationHistory.Create(
            ticketCode, memberPackage.Id, memberPackage.MemberId, cancelDate, totalPaid, usedValue,
            command.CancelFee, command.RefundAmount, command.RefundAmount > 0 ? (command.RefundDate ?? cancelDate) : null,
            command.RefundPaymentMethod ?? PaymentMethodType.Cash, refundExpense?.Id, command.Reason, command.Note,
            memberPackage.Status, currentUserName, effectiveSalesUserId,
            netCollectableFee, paidAmount, recordedMethod, cancelFeeInvoice?.Id, ticketStatus);

        if (ticketStatus == CancellationTicketStatus.Active)
        {
            await lifecycleService.ExecutePackageCancellationAsync(
                memberPackage, command.Reason, currentUserName, cancelFeeInvoice?.Id, cancellationToken);
        }

        await unitOfWork.ExecuteInTransactionAsync(async () =>
        {
            if (cancelFeeInvoice is not null) await invoiceRepository.AddAsync(cancelFeeInvoice, cancellationToken);
            if (cancelFeePayment is not null) await invoiceRepository.AddPaymentAsync(cancelFeePayment, cancellationToken);
            if (refundExpense is not null) await expenseRepository.AddAsync(refundExpense, cancellationToken);
            await cancellationRepository.AddAsync(ticket, cancellationToken);
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }, cancellationToken);

        var detail = await cancellationRepository.GetCancellationTicketDetailAsync(ticket.Id, cancellationToken);
        if (detail is not null)
        {
            detail.PaymentInfo = paymentInfo;
            var notifyTitle = ticketStatus == CancellationTicketStatus.PendingPayment
                ? "Phiếu hủy hợp đồng chờ thanh toán"
                : "Phiếu hủy hợp đồng";
            var notifyBody = ticketStatus == CancellationTicketStatus.PendingPayment
                ? $"Đã lập phiếu hủy {detail.TicketCode} cho hợp đồng {memberPackage.ContractNumber ?? detail.TicketCode}, đang chờ thanh toán phí hủy {NotificationFormatter.Currency(netCollectableFee)}."
                : $"Đã lập phiếu hủy hợp đồng {memberPackage.ContractNumber ?? detail.TicketCode} (Lý do: {command.Reason}).";
            await notificationService.NotifyActivityAsync(
                notifyTitle,
                notifyBody,
                NotificationType.Document,
                cancellationToken: cancellationToken);
        }

        return detail is not null
            ? Result.Success(detail)
            : Result.Failure<CancellationTicketDetailDto>(ContractTicketErrors.CancellationCreateFailed);
    }

    private async Task<(Guid? UserId, string Name)?> ResolveActorAsync(Guid? salesEmployeeId, CancellationToken cancellationToken)
    {
        if (employeeRepository is not null)
            return await employeeRepository.ResolveActorAsync(salesEmployeeId, currentUserService.UserId, currentUserService.Email, cancellationToken);

        var parsedUserId = Guid.TryParse(currentUserService.UserId, out var uid) ? uid : (Guid?)null;
        return (salesEmployeeId ?? parsedUserId, currentUserService.Email ?? ElectronicContractDefaults.SystemActorName);
    }

    private async Task<Result<(Invoice? Invoice, Payment? Payment, PaymentGatewayInfoDto? PaymentInfo, string TicketStatus, decimal PaidAmount, string? PaymentMethod)>> PrepareCollectableFeeAsync(
        MemberPackage memberPackage,
        string ticketCode,
        decimal netCollectableFee,
        string? requestedPaymentMethod,
        DateTime nowUtc,
        DateOnly todayVn,
        Guid? actorUserId,
        CancellationToken cancellationToken)
    {
        if (netCollectableFee <= 0m)
            return Result.Success<(Invoice?, Payment?, PaymentGatewayInfoDto?, string, decimal, string?)>((null, null, null, CancellationTicketStatus.Active, 0m, null));

        var memberDetail = await memberRepository.GetMemberDetailByIdAsync(memberPackage.MemberId, cancellationToken);
        var customerName = memberDetail?.FullName ?? memberPackage.MemberId.ToString()[..8];
        var invoiceNumber = await invoiceRepository.GenerateNextInvoiceNumberAsync(todayVn, cancellationToken);
        var description = $"Phí hủy hợp đồng {memberPackage.ContractNumber ?? memberPackage.Id.ToString()[..8]} - Phiếu {ticketCode}";
        var normalizedMethod = string.IsNullOrWhiteSpace(requestedPaymentMethod)
            ? null
            : requestedPaymentMethod.Trim().ToUpperInvariant();

        if (string.Equals(normalizedMethod, PaymentMethodType.Cash, StringComparison.OrdinalIgnoreCase))
        {
            var paidInvoice = Invoice.CreatePaid(
                invoiceNumber,
                InvoiceReferenceType.PackageCancellation,
                memberPackage.Id,
                netCollectableFee,
                netCollectableFee,
                nowUtc,
                memberPackage.MemberId,
                customerName,
                memberDetail?.PhoneNumber,
                actorUserId,
                description: description);
            var cashPayment = Payment.CreateSuccess(
                paidInvoice.Id,
                PaymentMethodType.Cash,
                netCollectableFee,
                nowUtc,
                $"PAY-{invoiceNumber}",
                actorUserId);
            return Result.Success<(Invoice?, Payment?, PaymentGatewayInfoDto?, string, decimal, string?)>(
                (paidInvoice, cashPayment, null, CancellationTicketStatus.Active, netCollectableFee, PaymentMethodType.Cash));
        }

        var pendingInvoice = Invoice.Create(
            invoiceNumber,
            InvoiceReferenceType.PackageCancellation,
            memberPackage.Id,
            netCollectableFee,
            netCollectableFee,
            memberPackage.MemberId,
            customerName,
            memberDetail?.PhoneNumber,
            actorUserId,
            description: description);

        if (normalizedMethod is not null && PaymentMethodType.IsOnlineGateway(normalizedMethod) && paymentService is not null)
        {
            var orderCode = OrderCodeGenerator.NextOrderCode();
            var gatewayResult = await paymentService.CreatePaymentLinkAsync(
                new CreatePaymentRequest(
                    orderCode,
                    netCollectableFee,
                    $"Phi huy {ticketCode}",
                    customerName,
                    memberDetail?.Email,
                    memberDetail?.PhoneNumber),
                cancellationToken);
            if (!gatewayResult.IsSuccess)
                return Result.Failure<(Invoice?, Payment?, PaymentGatewayInfoDto?, string, decimal, string?)>(gatewayResult.Error);

            var gatewayPayment = Payment.Create(
                pendingInvoice.Id,
                PaymentMethodType.VietQr,
                netCollectableFee,
                orderCode.ToString(),
                actorUserId,
                null,
                gatewayResult.Value.ExpiresAt);
            var paymentInfo = PaymentGatewayInfoDto.FromGateway(gatewayResult.Value, pendingInvoice, netCollectableFee);
            return Result.Success<(Invoice?, Payment?, PaymentGatewayInfoDto?, string, decimal, string?)>(
                (pendingInvoice, gatewayPayment, paymentInfo, CancellationTicketStatus.PendingPayment, 0m, PaymentMethodType.VietQr));
        }

        return Result.Success<(Invoice?, Payment?, PaymentGatewayInfoDto?, string, decimal, string?)>(
            (pendingInvoice, null, null, CancellationTicketStatus.PendingPayment, 0m, null));
    }
}
