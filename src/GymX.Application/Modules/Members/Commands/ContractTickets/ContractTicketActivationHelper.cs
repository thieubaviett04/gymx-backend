using GymX.Application.Common.Interfaces.Repositories;
using GymX.Application.Modules.Members.Helpers;
using GymX.Application.Modules.Payments.DTOs;
using GymX.Domain.Constants;
using GymX.Domain.Constants.Members;
using GymX.Domain.Entities.Members;

namespace GymX.Application.Modules.Members.Commands.ContractTickets;

internal static class ContractTicketActivationHelper
{
    public static void ActivateFreezeTicket(
        MemberPackageFreezeHistory freezeTicket,
        MemberPackage memberPackage,
        decimal paidAmount,
        bool activateImmediately,
        IMemberPackageRepository memberPackageRepository)
    {
        if (freezeTicket.Status != FreezeTicketStatus.PendingPayment)
        {
            return;
        }

        var extDays = activateImmediately ? freezeTicket.FreezeDays : 0;
        var targetStatus = activateImmediately
            ? FreezeTicketStatus.Active
            : FreezeTicketStatus.Scheduled;

        freezeTicket.MarkActive(paidAmount, extDays, targetStatus);

        if (activateImmediately && memberPackage.Status != MemberPackageStatus.Suspended)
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

    public static void ActivateRenewalTicket(
        MemberPackageRenewalHistory renewalTicket,
        MemberPackage memberPackage,
        decimal paidAmount,
        PackageRenewalPaymentPayload? payload,
        IMemberPackageRepository memberPackageRepository)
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

    public static async Task<bool> MaterializeOrActivateTransferTicketAsync(
        MemberPackageTransferHistory transferTicket,
        MemberPackage sourcePackage,
        decimal paidAmount,
        IGenericRepository<MemberPackageFreezeHistory>? freezeHistoryRepository,
        IMemberPackageRepository memberPackageRepository,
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

        if (freezeHistoryRepository is not null)
        {
            var pendingSourceFreezes = (await freezeHistoryRepository.GetAllAsync(cancellationToken))
                .Where(f => f.MemberPackageId == sourcePackage.Id &&
                     (f.Status == FreezeTicketStatus.Scheduled || f.Status == FreezeTicketStatus.PendingPayment))
                .ToList();

            foreach (var freezeTicket in pendingSourceFreezes)
            {
                freezeTicket.Cancel("Hợp đồng đã được sang nhượng", actorName ?? "System");
            }
        }

        var newPackage = MemberPackage.Create(
            transferTicket.TargetMemberId,
            sourcePackage.PackageId,
            transferTicket.TransferredDebtAmount,
            transferTicket.NewStartDate,
            transferTicket.NewEndDate,
            transferTicket.RemainingSessions,
            registeredBy: actingUserId ?? transferTicket.SalesEmployeeId,
            totalSessions: sourcePackage.TotalSessions,
            trainerId: transferTicket.TargetTrainerId ?? sourcePackage.TrainerId);

        newPackage.SetContractMetadata(
            transferTicket.NewContractNumber ?? VatPricingHelper.GenerateTicketCode("HD"),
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

    public static async Task RevertTransferOnCancelAsync(
        MemberPackageTransferHistory transferTicket,
        IMemberPackageRepository memberPackageRepository,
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

    public static (decimal OldUnitPrice, decimal NewUnitPrice, decimal UpgradeFee) CalculateTrainerUpgradeFee(
        bool isPtPackage,
        Guid? sourceTrainerId,
        decimal? sourceTrainerPricePerSession,
        Guid? targetTrainerId,
        decimal? targetTrainerPricePerSession,
        decimal packagePriceAtPurchase,
        int? totalSessions,
        int? remainingSessions)
    {
        if (!isPtPackage || !targetTrainerId.HasValue || targetTrainerId == sourceTrainerId)
        {
            return (sourceTrainerPricePerSession ?? 0m, targetTrainerPricePerSession ?? 0m, 0m);
        }

        var fallbackUnitPrice = totalSessions is > 0 && packagePriceAtPurchase > 0
            ? Math.Round(packagePriceAtPurchase / totalSessions.Value, 0, MidpointRounding.AwayFromZero)
            : 0m;

        var oldUnitPrice = sourceTrainerPricePerSession is > 0
            ? sourceTrainerPricePerSession.Value
            : fallbackUnitPrice;

        var newUnitPrice = targetTrainerPricePerSession is > 0
            ? targetTrainerPricePerSession.Value
            : oldUnitPrice;

        var sessions = remainingSessions ?? totalSessions ?? 0;
        var upgradeFee = newUnitPrice > oldUnitPrice && sessions > 0
            ? (newUnitPrice - oldUnitPrice) * sessions
            : 0m;

        return (oldUnitPrice, newUnitPrice, upgradeFee);
    }
}
