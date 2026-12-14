using GymX.Application.Common.Interfaces;
using GymX.Application.Common.Interfaces.Repositories;
using GymX.Application.Modules.Payments.DTOs;
using GymX.Domain.Constants;
using GymX.Domain.Constants.Contracts;
using GymX.Domain.Entities.Members;

namespace GymX.Infrastructure.Services;

public sealed class ContractTicketLifecycleService(
    IMemberPackageRepository memberPackageRepository,
    IContractFreezeRepository contractFreezeRepository)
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

        var vnToday = DateOnly.FromDateTime(DateTime.UtcNow.AddHours(7));
        var shouldActivateNow = activateImmediately && freezeTicket.FreezeStartDate <= vnToday;
        var extDays = shouldActivateNow ? freezeTicket.FreezeDays : 0;
        var targetStatus = shouldActivateNow
            ? FreezeTicketStatus.Active
            : FreezeTicketStatus.Scheduled;

        freezeTicket.MarkActive(paidAmount, extDays, targetStatus);

        if (shouldActivateNow && memberPackage.Status != MemberPackageStatus.Suspended)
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

    public void ActivateRenewalTicket(
        MemberPackageRenewalHistory renewalTicket,
        MemberPackage memberPackage,
        decimal paidAmount,
        PackageRenewalPaymentPayload? payload)
    {
        if (renewalTicket.Status != RenewalTicketStatus.PendingPayment)
        {
            return;
        }

        var newEndDate = payload?.NewEndDate ?? renewalTicket.NewEndDate;
        var additionalSessions = payload?.AdditionalSessions
            ?? (renewalTicket.AddedSessions > 0 ? renewalTicket.AddedSessions : (int?)null);
        var preVat = Math.Max(0m, renewalTicket.TotalAmount - renewalTicket.VatAmount);
        var price = payload is not null
            ? Math.Max(0m, payload.Price - renewalTicket.VatAmount)
            : preVat;

        memberPackage.Renew(newEndDate, additionalSessions, price, renewalTicket.VatAmount);
        memberPackage.RecordRenewalMetadata(renewalTicket.TicketCode, renewalTicket.Note);
        memberPackageRepository.Update(memberPackage);
        renewalTicket.MarkActive(paidAmount);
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
            if (transferTicket.Status == TransferTicketStatus.PendingPayment)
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
            freezeTicket.Cancel("Hợp đồng đã được sang nhượng", actorName ?? "System");
        }

        var vnToday = DateOnly.FromDateTime(DateTime.UtcNow.AddHours(7));
        var contractNumber = string.IsNullOrWhiteSpace(transferTicket.NewContractNumber)
            ? await memberPackageRepository.GenerateNextContractNumberAsync(vnToday, cancellationToken)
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
            null,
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
        var sourceMp = await memberPackageRepository.GetByIdAsync(transferTicket.SourceMemberPackageId, cancellationToken);
        if (sourceMp is not null && sourceMp.Status == MemberPackageStatus.TransferredOut)
        {
            sourceMp.RevokeTransfer();
            memberPackageRepository.Update(sourceMp);
        }

        if (transferTicket.TargetMemberPackageId.HasValue)
        {
            var targetMp = await memberPackageRepository.GetByIdAsync(transferTicket.TargetMemberPackageId.Value, cancellationToken);
            if (targetMp is not null && targetMp.Status != MemberPackageStatus.Cancelled)
            {
                targetMp.Cancel(reason ?? $"Hủy phiếu sang nhượng {transferTicket.TicketCode}", cancelledByName ?? "System");
                memberPackageRepository.Update(targetMp);
            }
        }

        transferTicket.Cancel(reason, cancelledByName);
    }
}
