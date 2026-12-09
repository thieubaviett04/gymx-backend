using GymX.Domain.Entities.Members;

namespace GymX.Application.Common.Interfaces;

public interface IMemberViolationEnforcementService
{
    Task<int> SuspendActiveContractsAsync(
        Member member,
        string violationCode,
        int suspensionDays,
        CancellationToken cancellationToken = default);

    Task<int> LockMemberAccountAndContractsAsync(
        Member member,
        string violationCode,
        CancellationToken cancellationToken = default);

    Task RestoreMemberAccountAndContractsAsync(
        Member member,
        CancellationToken cancellationToken = default);

    Task<(DateOnly? FromDate, DateOnly? UntilDate)> GetViolationSuspensionWindowAsync(
        Guid memberId,
        CancellationToken cancellationToken = default);

    Task<int> RescheduleViolationSuspensionUntilAsync(
        Guid memberId,
        DateOnly suspendedUntil,
        CancellationToken cancellationToken = default);

    Task<int> AutoUnlockExpiredSuspensionsAsync(
        CancellationToken cancellationToken = default);

    Task LockUserAccountAsync(
        Guid userId,
        CancellationToken cancellationToken = default);
}
