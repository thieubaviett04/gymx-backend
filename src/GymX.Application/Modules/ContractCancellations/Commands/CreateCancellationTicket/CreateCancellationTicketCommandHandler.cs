using GymX.Application.Common.Interfaces;
using GymX.Application.Common.Interfaces.Repositories;
using GymX.Application.Modules.ContractCancellations.DTOs.Response;
using GymX.Domain.Common.Models;
using GymX.Domain.Constants;
using GymX.Domain.Constants.Finance;
using GymX.Domain.Constants.Contracts;
using GymX.Domain.Entities.Finance;
using GymX.Domain.Entities.Members;
using GymX.Domain.Errors;
using MediatR;

namespace GymX.Application.Modules.ContractCancellations.Commands.CreateCancellationTicket;

public sealed class CreateCancellationTicketCommandHandler(
    IMemberRepository memberRepository,
    IMemberPackageRepository memberPackageRepository,
    IContractCancellationRepository cancellationRepository,
    IContractFreezeRepository contractFreezeRepository,
    IContractRenewalRepository contractRenewalRepository,
    IInvoiceRepository invoiceRepository,
    IExpenseRepository expenseRepository,
    ICurrentUserService currentUserService,
    INotificationService notificationService,
    IUnitOfWork unitOfWork,
    IEmployeeRepository? employeeRepository = null,
    IElectronicContractRepository? electronicContractRepository = null)
    : IRequestHandler<CreateCancellationTicketCommand, Result<CancellationTicketDetailDto>>
{
    public async Task<Result<CancellationTicketDetailDto>> Handle(
        CreateCancellationTicketCommand command,
        CancellationToken cancellationToken)
    {
        var memberPackage = await memberPackageRepository.GetByIdAndMemberIdAsync(command.PackageId, command.MemberId, cancellationToken);
        if (memberPackage is null)
            return Result.Failure<CancellationTicketDetailDto>(MemberPackageErrors.NotFound);

        if (memberPackage.Status == MemberPackageStatus.Cancelled ||
            memberPackage.Status == MemberPackageStatus.TransferredOut ||
            memberPackage.Status == MemberPackageStatus.Locked)
            return Result.Failure<CancellationTicketDetailDto>(
                Error.Conflict(MemberPackageErrors.InvalidStatus.Code, "Hợp đồng đã hủy, đã sang nhượng hoặc đang bị khóa."));

        if (command.CancelFee < 0 || command.RefundAmount < 0)
            return Result.Failure<CancellationTicketDetailDto>(ContractTicketErrors.CancellationInvalidAmount);

        if (memberPackage.Status == MemberPackageStatus.PendingSignature &&
            (command.CancelFee > 0m || command.RefundAmount > 0m))
        {
            return Result.Failure<CancellationTicketDetailDto>(
                Error.Validation(
                    ContractTicketErrors.CancellationInvalidAmount.Code,
                    "Hợp đồng đang chờ ký chưa phát sinh hiệu lực, không thể thu phí hủy hoặc hoàn tiền."));
        }

        var invoices = await invoiceRepository.GetByReferenceIdAsync(memberPackage.Id, cancellationToken);
        var totalPaid = invoices
            .Where(i =>
                string.Equals(i.Status, InvoiceStatus.Paid, StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(i.ReferenceType, InvoiceReferenceType.PackageFreeze, StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(i.ReferenceType, InvoiceReferenceType.PackageTransfer, StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(i.ReferenceType, InvoiceReferenceType.PackageCancellation, StringComparison.OrdinalIgnoreCase))
            .Sum(i => i.TotalAmount);

        var maxRefundable = Math.Max(0m, totalPaid - command.CancelFee);
        if (command.RefundAmount > maxRefundable)
        {
            return Result.Failure<CancellationTicketDetailDto>(
                Error.Validation(
                    ContractTicketErrors.CancellationRefundExceedsPaid.Code,
                    $"Số tiền hoàn trả không được vượt quá tổng đã thu sau khi trừ phí hủy ({maxRefundable:N0} đ)."));
        }

        var todayVn = DateOnly.FromDateTime(DateTime.UtcNow.AddHours(7));
        var cancelDate = command.CancelDate ?? todayVn;
        if (cancelDate < todayVn)
        {
            return Result.Failure<CancellationTicketDetailDto>(MemberPackageErrors.PastCancelDateNotAllowed);
        }

        var usedValue = memberPackage.CalculateUsedValue(cancelDate);
        var ticketCode = string.IsNullOrWhiteSpace(command.TicketCode)
            ? await cancellationRepository.GenerateNextCancellationTicketCodeAsync(todayVn, cancellationToken)
            : command.TicketCode.Trim();

        var previousStatus = memberPackage.Status;
        var currentUserId = Guid.TryParse(currentUserService.UserId, out var uid) ? uid : (Guid?)null;
        var effectiveSalesUserId = command.SalesEmployeeId ?? currentUserId;
        var currentUserName = currentUserService.Email ?? "System";
        if (command.SalesEmployeeId.HasValue && employeeRepository is not null)
        {
            var performer = await employeeRepository.ResolvePerformerAsync(command.SalesEmployeeId.Value, cancellationToken);
            if (performer is null)
            {
                return Result.Failure<CancellationTicketDetailDto>(EmployeeErrors.PerformerNotFound);
            }
            effectiveSalesUserId = performer.Value.UserId;
            currentUserName = performer.Value.FullName;
        }
        else if (currentUserId.HasValue && employeeRepository is not null)
        {
            var currentPerformer = await employeeRepository.ResolvePerformerAsync(currentUserId.Value, cancellationToken);
            if (currentPerformer is not null)
            {
                currentUserName = currentPerformer.Value.FullName;
            }
        }

        Guid? expenseId = null;
        Expense? refundExpense = null;
        if (command.RefundAmount > 0)
        {
            var expenseCode = await expenseRepository.GenerateNextExpenseCodeAsync(todayVn, cancellationToken);
            refundExpense = Expense.Create(
                expenseCode,
                ExpenseCategory.Other,
                command.RefundAmount,
                command.RefundDate ?? cancelDate,
                $"Hoàn tiền hủy hợp đồng {memberPackage.ContractNumber ?? memberPackage.Id.ToString()[..8]} - Phiếu {ticketCode}",
                effectiveSalesUserId ?? Guid.Empty);
            expenseId = refundExpense.Id;
        }

        var remainingValue = Math.Max(0m, totalPaid - usedValue);
        Invoice? cancelFeeInvoice = null;
        Payment? cancelFeePayment = null;
        if (command.CancelFee > 0m && command.RefundAmount <= 0m)
        {
            var netCollectableFee = Math.Max(0m, command.CancelFee - remainingValue);
            if (netCollectableFee > 0m)
            {
                var nowUtc = DateTime.UtcNow;
                var memberDetail = await memberRepository.GetMemberDetailByIdAsync(memberPackage.MemberId, cancellationToken);
                var customerName = memberDetail?.FullName ?? memberPackage.MemberId.ToString()[..8];
                var customerPhone = memberDetail?.PhoneNumber;
                var invoiceNumber = await invoiceRepository.GenerateNextInvoiceNumberAsync(DateOnly.FromDateTime(nowUtc.AddHours(7)), cancellationToken);
                cancelFeeInvoice = Invoice.CreatePaid(
                    invoiceNumber,
                    InvoiceReferenceType.PackageCancellation,
                    memberPackage.Id,
                    netCollectableFee,
                    netCollectableFee,
                    nowUtc,
                    memberPackage.MemberId,
                    customerName,
                    customerPhone,
                    effectiveSalesUserId,
                    description: $"Phí hủy hợp đồng {memberPackage.ContractNumber ?? memberPackage.Id.ToString()[..8]} - Phiếu {ticketCode}");
                cancelFeePayment = Payment.CreateSuccess(
                    cancelFeeInvoice.Id,
                    PaymentMethodType.Cash,
                    netCollectableFee,
                    nowUtc,
                    $"PAY-{invoiceNumber}",
                    effectiveSalesUserId);
            }
        }

        var ticket = MemberPackageCancellationHistory.Create(
            ticketCode,
            memberPackage.Id,
            memberPackage.MemberId,
            cancelDate,
            totalPaid,
            usedValue,
            command.CancelFee,
            command.RefundAmount,
            command.RefundAmount > 0 ? (command.RefundDate ?? cancelDate) : null,
            command.RefundPaymentMethod ?? PaymentMethodType.Cash,
            expenseId,
            command.Reason,
            command.Note,
            previousStatus,
            currentUserName,
            effectiveSalesUserId);

        memberPackage.Cancel(command.Reason, currentUserName);

        var activeOrScheduledFreezes = await contractFreezeRepository.GetOpenByPackageIdAsync(
            memberPackage.Id,
            cancellationToken);
        foreach (var freezeTicket in activeOrScheduledFreezes)
        {
            freezeTicket.Cancel("Hợp đồng đã bị hủy", currentUserName);
        }

        var pendingRenewals = await contractRenewalRepository.GetPendingByPackageIdAsync(
            memberPackage.Id,
            cancellationToken);
        foreach (var renewalTicket in pendingRenewals)
        {
            renewalTicket.Cancel("Hợp đồng đã bị hủy", currentUserName);
        }

        foreach (var inv in invoices.Where(i => i.Status == InvoiceStatus.Pending))
        {
            inv.Cancel();
        }

        if (electronicContractRepository is not null)
        {
            var pendingContract = await electronicContractRepository.GetByReferenceAsync(
                ElectronicContractDocumentType.Registration,
                memberPackage.Id,
                cancellationToken);
            if (pendingContract is not null && !pendingContract.IsSigned() && !pendingContract.IsCancelled())
            {
                pendingContract.MarkCancelled();
                electronicContractRepository.Update(pendingContract);
            }
        }

        await unitOfWork.ExecuteInTransactionAsync(async () =>
        {
            if (cancelFeeInvoice is not null)
            {
                await invoiceRepository.AddAsync(cancelFeeInvoice, cancellationToken);
            }
            if (cancelFeePayment is not null)
            {
                await invoiceRepository.AddPaymentAsync(cancelFeePayment, cancellationToken);
            }
            if (refundExpense is not null)
            {
                await expenseRepository.AddAsync(refundExpense, cancellationToken);
            }
            await cancellationRepository.AddAsync(ticket, cancellationToken);
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }, cancellationToken);

        var detail = await cancellationRepository.GetCancellationTicketDetailAsync(ticket.Id, cancellationToken);
        if (detail is not null)
        {
            await notificationService.NotifyActivityAsync(
                "Phiếu hủy hợp đồng",
                $"Đã lập phiếu hủy hợp đồng {memberPackage.ContractNumber ?? detail.TicketCode} (Lý do: {command.Reason}).",
                NotificationType.Document,
                cancellationToken: cancellationToken);
        }

        return detail is not null
            ? Result.Success(detail)
            : Result.Failure<CancellationTicketDetailDto>(ContractTicketErrors.CancellationCreateFailed);
    }
}
