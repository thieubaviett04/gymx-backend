using GymX.Application.Common.Interfaces;
using GymX.Application.Common.Interfaces.Repositories;
using GymX.Application.Modules.ContractCancellations.DTOs.Response;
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
    IContractFreezeRepository contractFreezeRepository,
    IContractRenewalRepository contractRenewalRepository,
    IInvoiceRepository invoiceRepository,
    IExpenseRepository expenseRepository,
    ICurrentUserService currentUserService,
    INotificationService notificationService,
    IUnitOfWork unitOfWork,
    IEmployeeRepository? employeeRepository = null,
    IElectronicContractRepository? electronicContractRepository = null,
    IDateTimeProvider? dateTimeProvider = null)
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
        if (command.RefundAmount > maxRefundable)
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

        var (cancelFeeInvoice, cancelFeePayment) = await CreateNetCancelFeeIfNeededAsync(
            memberPackage, ticketCode, totalPaid, usedValue, command.CancelFee, command.RefundAmount,
            nowUtc, todayVn, effectiveSalesUserId, cancellationToken);

        var previousStatus = memberPackage.Status;
        var ticket = MemberPackageCancellationHistory.Create(
            ticketCode, memberPackage.Id, memberPackage.MemberId, cancelDate, totalPaid, usedValue,
            command.CancelFee, command.RefundAmount, command.RefundAmount > 0 ? (command.RefundDate ?? cancelDate) : null,
            command.RefundPaymentMethod ?? PaymentMethodType.Cash, refundExpense?.Id, command.Reason, command.Note,
            previousStatus, currentUserName, effectiveSalesUserId);

        memberPackage.Cancel(command.Reason, currentUserName);
        await CancelRelatedArtifactsAsync(memberPackage.Id, currentUserName, cancellationToken);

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

    private async Task<(Guid? UserId, string Name)?> ResolveActorAsync(Guid? salesEmployeeId, CancellationToken cancellationToken)
    {
        if (employeeRepository is not null)
            return await employeeRepository.ResolveActorAsync(salesEmployeeId, currentUserService.UserId, currentUserService.Email, cancellationToken);

        var parsedUserId = Guid.TryParse(currentUserService.UserId, out var uid) ? uid : (Guid?)null;
        return (salesEmployeeId ?? parsedUserId, currentUserService.Email ?? ElectronicContractDefaults.SystemActorName);
    }

    private async Task<(Invoice? Invoice, Payment? Payment)> CreateNetCancelFeeIfNeededAsync(
        MemberPackage memberPackage,
        string ticketCode,
        decimal totalPaid,
        decimal usedValue,
        decimal cancelFee,
        decimal refundAmount,
        DateTime nowUtc,
        DateOnly todayVn,
        Guid? actorUserId,
        CancellationToken cancellationToken)
    {
        var netCollectableFee = MemberPackageCancellationHistory.CalculateNetCollectableFee(
            totalPaid, usedValue, cancelFee, refundAmount);
        if (netCollectableFee <= 0m)
            return (null, null);

        var memberDetail = await memberRepository.GetMemberDetailByIdAsync(memberPackage.MemberId, cancellationToken);
        var customerName = memberDetail?.FullName ?? memberPackage.MemberId.ToString()[..8];
        var invoiceNumber = await invoiceRepository.GenerateNextInvoiceNumberAsync(todayVn, cancellationToken);
        var invoice = Invoice.CreatePaid(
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
            description: $"Phí hủy hợp đồng {memberPackage.ContractNumber ?? memberPackage.Id.ToString()[..8]} - Phiếu {ticketCode}");
        var payment = Payment.CreateSuccess(
            invoice.Id,
            PaymentMethodType.Cash,
            netCollectableFee,
            nowUtc,
            $"PAY-{invoiceNumber}",
            actorUserId);
        return (invoice, payment);
    }

    private async Task CancelRelatedArtifactsAsync(Guid memberPackageId, string cancelledByName, CancellationToken cancellationToken)
    {
        foreach (var freezeTicket in await contractFreezeRepository.GetOpenByPackageIdAsync(memberPackageId, cancellationToken))
            freezeTicket.Cancel("Hợp đồng đã bị hủy", cancelledByName);

        foreach (var renewalTicket in await contractRenewalRepository.GetPendingByPackageIdAsync(memberPackageId, cancellationToken))
        {
            renewalTicket.Cancel("Hợp đồng đã bị hủy", cancelledByName);
            await RevokePendingElectronicContractAsync(ElectronicContractDocumentType.Renewal, renewalTicket.Id, cancellationToken);
        }

        foreach (var invoice in (await invoiceRepository.GetByReferenceIdAsync(memberPackageId, cancellationToken))
                     .Where(i => i.Status == InvoiceStatus.Pending))
        {
            invoice.Cancel();
        }

        await RevokePendingElectronicContractAsync(ElectronicContractDocumentType.Registration, memberPackageId, cancellationToken);
    }

    private async Task RevokePendingElectronicContractAsync(string documentType, Guid referenceId, CancellationToken cancellationToken)
    {
        if (electronicContractRepository is null)
            return;

        var pendingContract = await electronicContractRepository.GetByReferenceAsync(documentType, referenceId, cancellationToken);
        if (pendingContract is not null && !pendingContract.IsSigned() && !pendingContract.IsCancelled())
        {
            pendingContract.MarkCancelled();
            electronicContractRepository.Update(pendingContract);
        }
    }
}
