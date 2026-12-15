using GymX.Application.Common.Interfaces;
using GymX.Application.Common.Interfaces.Repositories;
using GymX.Application.Modules.Payments.DTOs;
using GymX.Domain.Constants;
using GymX.Domain.Constants.Contracts;
using GymX.Domain.Entities.Members;

namespace GymX.Infrastructure.Services;

public sealed class ContractTicketLifecycleService(
    IMemberPackageRepository memberPackageRepository,
    IContractFreezeRepository contractFreezeRepository,
    IDateTimeProvider dateTimeProvider)
    : IContractTicketLifecycleService
{
    public void ActivateFreezeTicket(
        MemberPackageFreezeHistory freezeTicket,
        MemberPackage memberPackage,
        decimal paidAmount,
        bool activateImmediately)
    {
        if (freezeTicket.Status != FreezeTicketStatus.PendingPayment)
        {
            return;
        }

        var todayVietnam = dateTimeProvider.TodayVietnam;
        var shouldActivateNow = activateImmediately && freezeTicket.FreezeStartDate <= todayVietnam;
        var extensionDays = shouldActivateNow ? freezeTicket.FreezeDays : 0;
        var targetStatus = shouldActivateNow
            ? FreezeTicketStatus.Active
            : FreezeTicketStatus.Scheduled;

        freezeTicket.MarkActive(paidAmount, extensionDays, targetStatus);

        if (shouldActivateNow && memberPackage.Status != MemberPackageStatus.Suspended)
        {
            memberPackage.Suspend(
                freezeTicket.ResumeDate,
                freezeTicket.Reason,
                freezeTicket.FreezeStartDate,
                freezeTicket.TotalAmount,
                freezeTicket.TicketCode,
                freezeTicket.Note);
            memberPackage.AdjustDatesForFreeze(extensionDays);
            memberPackageRepository.Update(memberPackage);
        }
    }

    public void ActivateRenewalTicket(
        MemberPackageRenewalHistory renewalTicket,
        MemberPackage memberPackage,
        decimal paidAmount,
        PackageRenewalPaymentPayload? payload)
    {
        if (renewalTicket.Status != RenewalTicketStatus.PendingPayment &&
            renewalTicket.Status != RenewalTicketStatus.PendingSignature)
        {
            return;
        }

        var todayVietnam = dateTimeProvider.TodayVietnam;
        var shouldActivateNow = renewalTicket.ActivateImmediately && renewalTicket.ExtensionDate <= todayVietnam;

        if (!shouldActivateNow)
        {
            memberPackage.RecordRenewalMetadata(renewalTicket.TicketCode, renewalTicket.Note);
            memberPackageRepository.Update(memberPackage);
            renewalTicket.MarkScheduled(paidAmount);
            return;
        }

        var newEndDate = payload?.NewEndDate ?? renewalTicket.NewEndDate;
        var additionalSessions = payload?.AdditionalSessions
            ?? (renewalTicket.AddedSessions > 0 ? renewalTicket.AddedSessions : (int?)null);
        var preVatAmount = renewalTicket.GetPreVatAmount();
        var effectivePrice = payload is not null
            ? Math.Max(0m, payload.Price - renewalTicket.VatAmount)
            : preVatAmount;

        memberPackage.Renew(newEndDate, additionalSessions, effectivePrice, renewalTicket.VatAmount);
        memberPackage.RecordRenewalMetadata(renewalTicket.TicketCode, renewalTicket.Note);
        memberPackageRepository.Update(memberPackage);
        renewalTicket.MarkActive(paidAmount);
    }

    public void RevertRenewalOnCancel(
        MemberPackageRenewalHistory renewalTicket,
        MemberPackage? memberPackage,
        string? reason,
        string? cancelledByName)
    {
        if (memberPackage is not null && renewalTicket.Status == RenewalTicketStatus.Active)
        {
            var preVatAmount = renewalTicket.GetPreVatAmount();
            var targetStatus = !string.IsNullOrWhiteSpace(renewalTicket.PreviousPackageStatus)
                ? renewalTicket.PreviousPackageStatus
                : (memberPackage.Status == MemberPackageStatus.Suspended
                    ? MemberPackageStatus.Suspended
                    : MemberPackageStatus.Active);

            memberPackage.Renew(
                renewalTicket.PreviousEndDate,
                renewalTicket.AddedSessions > 0 ? -renewalTicket.AddedSessions : null,
                -preVatAmount,
                -renewalTicket.VatAmount,
                targetStatus);
            memberPackageRepository.Update(memberPackage);
        }

        renewalTicket.Cancel(reason, cancelledByName);
    }

    public async Task<bool> MaterializeOrActivateTransferTicketAsync(
        MemberPackageTransferHistory transferTicket,
        MemberPackage sourcePackage,
        decimal paidAmount,
        Guid? actingUserId,
        string? actorName,
        CancellationToken cancellationToken)
    {
        if (transferTicket.TargetMemberPackageId.HasValue)
        {
            if (transferTicket.Status == TransferTicketStatus.PendingPayment ||
                transferTicket.Status == TransferTicketStatus.PendingSignature)
            {
                transferTicket.MarkApproved(paidAmount, autoApproved: true);
            }

            return true;
        }

        if (sourcePackage.Status != MemberPackageStatus.Active)
        {
            return false;
        }

        sourcePackage.TransferTo(
            transferTicket.TargetMemberId,
            transferTicket.TotalAmount,
            transferTicket.FeePayer,
            transferTicket.TicketCode,
            transferTicket.Note);
        memberPackageRepository.Update(sourcePackage);

        var pendingSourceFreezes = await contractFreezeRepository.GetPendingOrScheduledByPackageIdAsync(
            sourcePackage.Id,
            cancellationToken);

        foreach (var freezeTicket in pendingSourceFreezes)
        {
            freezeTicket.Cancel("Hợp đồng đã được sang nhượng", actorName ?? ElectronicContractDefaults.SystemActorName);
        }

        var todayVietnam = dateTimeProvider.TodayVietnam;
        var contractNumber = string.IsNullOrWhiteSpace(transferTicket.NewContractNumber)
            ? await memberPackageRepository.GenerateNextContractNumberAsync(todayVietnam, cancellationToken)
            : transferTicket.NewContractNumber;

        var newPackage = MemberPackage.Create(
            transferTicket.TargetMemberId,
            sourcePackage.PackageId,
            transferTicket.TransferredDebtAmount,
            transferTicket.NewStartDate,
            transferTicket.NewEndDate,
            transferTicket.RemainingSessions,
            registeredBy: actingUserId ?? transferTicket.SalesEmployeeId,
            totalSessions: transferTicket.RemainingSessions,
            trainerId: transferTicket.TargetTrainerId ?? sourcePackage.TrainerId);

        newPackage.SetContractMetadata(
            contractNumber,
            transferTicket.TransferDate,
            0m,
            0m,
            0,
            0,
            transferTicket.SalesEmployeeId ?? sourcePackage.SalesEmployeeId,
            todayVietnam,
            sourcePackage.Terms,
            transferTicket.Note);

        if (transferTicket.ActivateImmediately)
        {
            newPackage.Activate();
        }
        else
        {
            newPackage.SetExpectedStartDate(transferTicket.NewStartDate, MemberPackageStatus.Active);
        }

        await memberPackageRepository.AddAsync(newPackage, cancellationToken);
        transferTicket.AttachTargetPackage(newPackage.Id);
        transferTicket.MarkApproved(paidAmount, autoApproved: true);
        return true;
    }

    public async Task RevertTransferOnCancelAsync(
        MemberPackageTransferHistory transferTicket,
        string? reason,
        string? cancelledByName,
        CancellationToken cancellationToken)
    {
        var sourcePackage = await memberPackageRepository.GetByIdAsync(transferTicket.SourceMemberPackageId, cancellationToken);
        if (sourcePackage is not null && sourcePackage.Status == MemberPackageStatus.TransferredOut)
        {
            sourcePackage.RevokeTransfer();
            memberPackageRepository.Update(sourcePackage);
        }

        if (transferTicket.TargetMemberPackageId.HasValue)
        {
            var targetPackage = await memberPackageRepository.GetByIdAsync(transferTicket.TargetMemberPackageId.Value, cancellationToken);
            if (targetPackage is not null && targetPackage.Status != MemberPackageStatus.Cancelled)
            {
                targetPackage.Cancel(
                    reason ?? $"Hủy phiếu sang nhượng {transferTicket.TicketCode}",
                    cancelledByName ?? ElectronicContractDefaults.SystemActorName);
                memberPackageRepository.Update(targetPackage);
            }
        }

        transferTicket.Cancel(reason, cancelledByName);
    }
}
