using GymX.Application.Common.Interfaces;
using GymX.Application.Common.Interfaces.Repositories;
using GymX.Domain.Constants;
using GymX.Domain.Entities.Members;

namespace GymX.Infrastructure.Services;

public sealed class MemberViolationEnforcementService(
    IMemberRepository memberRepository,
    IMemberPackageRepository memberPackageRepository,
    IMemberViolationRepository memberViolationRepository,
    IUserRepository userRepository,
    IContractFreezeRepository contractFreezeRepository,
    IContractRenewalRepository contractRenewalRepository,
    IContractTransferRepository contractTransferRepository,
    INotificationService notificationService,
    IUnitOfWork unitOfWork)
    : IMemberViolationEnforcementService
{
    public async Task<int> SuspendActiveContractsAsync(
        Member member,
        string violationCode,
        int suspensionDays,
        CancellationToken cancellationToken = default)
    {
        var todayVn = DateOnly.FromDateTime(DateTime.UtcNow.AddHours(7));
        var suspendedUntil = todayVn.AddDays(suspensionDays);
        var suspendReason = $"{MemberViolationPolicy.ViolationSuspendReasonPrefix}{suspensionDays} ngày do vi phạm ({violationCode})";

        member.Suspend();
        memberRepository.Update(member);

        var activePackages = await memberPackageRepository.GetActiveEntitiesByMemberIdAsync(member.Id, cancellationToken);
        foreach (var memberPackage in activePackages)
        {
            memberPackage.SuspendForViolation(todayVn, suspendedUntil, suspendReason);
            memberPackageRepository.Update(memberPackage);
        }

        return activePackages.Count;
    }

    public async Task<int> LockMemberAccountAndContractsAsync(
        Member member,
        string violationCode,
        CancellationToken cancellationToken = default)
    {
        var lockReason = $"Khóa tài khoản và hợp đồng do tái phạm nội quy ({violationCode})";

        member.Deactivate();
        memberRepository.Update(member);

        await LockUserAccountAsync(member.UserId, cancellationToken);

        var packages = await memberPackageRepository.GetAllNonTerminalByMemberIdAsync(member.Id, cancellationToken);
        foreach (var memberPackage in packages)
        {
            memberPackage.LockForViolation(lockReason);
            memberPackageRepository.Update(memberPackage);

            var openFreezes = await contractFreezeRepository.GetOpenByPackageIdAsync(memberPackage.Id, cancellationToken);
            foreach (var freezeTicket in openFreezes)
            {
                freezeTicket.Cancel(lockReason, RoleCode.Admin);
            }

            var pendingRenewals = await contractRenewalRepository.GetPendingByPackageIdAsync(memberPackage.Id, cancellationToken);
            foreach (var renewalTicket in pendingRenewals)
            {
                renewalTicket.Cancel(lockReason, RoleCode.Admin);
            }

            var pendingTransfers = await contractTransferRepository.GetPendingBySourcePackageIdAsync(memberPackage.Id, cancellationToken);
            foreach (var transferTicket in pendingTransfers)
            {
                transferTicket.Cancel(lockReason, RoleCode.Admin);
            }
        }

        return packages.Count;
    }

    public async Task RestoreMemberAccountAndContractsAsync(
        Member member,
        CancellationToken cancellationToken = default)
    {
        member.ClearViolationPenalty();
        memberRepository.Update(member);

        var user = await userRepository.GetByIdAsync(member.UserId, cancellationToken);
        if (user is not null && user.Status == AccountStatus.Locked)
        {
            user.SetAccountStatus(AccountStatus.Active);
            userRepository.Update(user);
        }

        var suspendedPackages = await memberPackageRepository.GetViolationSuspendedEntitiesByMemberIdAsync(member.Id, cancellationToken);
        foreach (var memberPackage in suspendedPackages)
        {
            if (memberPackage.IsSuspendedForViolation())
            {
                memberPackage.Reinstate();
                memberPackageRepository.Update(memberPackage);
            }
        }
    }

    public async Task<(DateOnly? FromDate, DateOnly? UntilDate)> GetViolationSuspensionWindowAsync(
        Guid memberId,
        CancellationToken cancellationToken = default)
    {
        DateOnly? fromDate = null;
        DateOnly? untilDate = null;

        var suspendedPackages = await memberPackageRepository.GetViolationSuspendedEntitiesByMemberIdAsync(memberId, cancellationToken);
        foreach (var memberPackage in suspendedPackages)
        {
            if (memberPackage.FreezeStartDate.HasValue &&
                (!fromDate.HasValue || memberPackage.FreezeStartDate.Value < fromDate.Value))
            {
                fromDate = memberPackage.FreezeStartDate.Value;
            }

            if (memberPackage.SuspendedUntil.HasValue &&
                (!untilDate.HasValue || memberPackage.SuspendedUntil.Value > untilDate.Value))
            {
                untilDate = memberPackage.SuspendedUntil.Value;
            }
        }

        if (!fromDate.HasValue || !untilDate.HasValue)
        {
            var latestSuspension = await memberViolationRepository.GetLatestApprovedSuspensionByMemberIdAsync(memberId, cancellationToken);
            if (latestSuspension is not null)
            {
                var baseUtc = latestSuspension.ReviewedAt ?? latestSuspension.CreatedDate;
                var violationStart = DateOnly.FromDateTime(baseUtc.AddHours(7));
                fromDate ??= violationStart;
                untilDate ??= violationStart.AddDays(Math.Max(1, latestSuspension.SuspensionDays ?? 7));
            }
        }

        return (fromDate, untilDate);
    }

    public async Task<int> RescheduleViolationSuspensionUntilAsync(
        Guid memberId,
        DateOnly suspendedUntil,
        CancellationToken cancellationToken = default)
    {
        var updatedCount = 0;
        var suspendedPackages = await memberPackageRepository.GetViolationSuspendedEntitiesByMemberIdAsync(memberId, cancellationToken);
        foreach (var memberPackage in suspendedPackages)
        {
            if (memberPackage.IsSuspendedForViolation())
            {
                memberPackage.UpdateViolationSuspensionUntil(suspendedUntil);
                memberPackageRepository.Update(memberPackage);
                updatedCount++;
            }
        }

        var latestSuspension = await memberViolationRepository.GetLatestApprovedSuspensionByMemberIdAsync(memberId, cancellationToken);
        if (latestSuspension is not null)
        {
            var baseUtc = latestSuspension.ReviewedAt ?? latestSuspension.CreatedDate;
            var startDate = DateOnly.FromDateTime(baseUtc.AddHours(7));
            var newDays = Math.Max(1, suspendedUntil.DayNumber - startDate.DayNumber);
            latestSuspension.RescheduleSuspensionDays(newDays);
            memberViolationRepository.Update(latestSuspension);
        }

        return updatedCount;
    }

    public async Task<int> AutoUnlockExpiredSuspensionsAsync(CancellationToken cancellationToken = default)
    {
        var todayVn = DateOnly.FromDateTime(DateTime.UtcNow.AddHours(7));
        var suspendedMembers = await memberRepository.GetViolationSuspendedMembersAsync(cancellationToken);
        if (suspendedMembers.Count == 0)
        {
            return 0;
        }

        var unlockedMembers = new List<Member>();

        foreach (var member in suspendedMembers)
        {
            if (member.CurrentViolationPolicy != MemberViolationPolicy.Suspend)
            {
                continue;
            }

            var (_, untilDate) = await GetViolationSuspensionWindowAsync(member.Id, cancellationToken);
            if (!untilDate.HasValue || untilDate.Value > todayVn)
            {
                continue;
            }

            member.Reactivate();
            memberRepository.Update(member);
            await RestoreMemberAccountAndContractsAsync(member, cancellationToken);
            unlockedMembers.Add(member);
        }

        if (unlockedMembers.Count == 0)
        {
            return 0;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        foreach (var unlockedMember in unlockedMembers)
        {
            await notificationService.NotifyActivityAsync(
                "Tự động mở khóa tài khoản hết hạn tạm ngưng",
                $"Hệ thống đã tự động mở khóa tài khoản và khôi phục gói tập cho hội viên {unlockedMember.MemberCode} sau khi hết thời hạn tạm ngưng.",
                NotificationType.System,
                additionalRecipientUserIds: [unlockedMember.UserId],
                cancellationToken: cancellationToken);
        }

        return unlockedMembers.Count;
    }

    public async Task LockUserAccountAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var user = await userRepository.GetByIdAsync(userId, cancellationToken);
        if (user is not null && !user.IsDeleted && user.Status != AccountStatus.Locked)
        {
            user.SetAccountStatus(AccountStatus.Locked);
            userRepository.Update(user);
        }
    }
}
