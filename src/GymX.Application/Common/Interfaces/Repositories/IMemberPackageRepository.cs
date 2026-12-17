using GymX.Application.Modules.Contracts.DTOs.Response;
using GymX.Application.Modules.ContractTransfers.DTOs.Response;
using GymX.Domain.Common.Models;
using GymX.Domain.Entities.Members;

namespace GymX.Application.Common.Interfaces.Repositories;

public interface IMemberPackageRepository : IGenericRepository<MemberPackage>
{
    Task<MemberPackage?> GetActiveByMemberIdAsync(Guid memberId, CancellationToken cancellationToken = default);
    Task<List<MemberPackage>> GetActiveEntitiesByMemberIdAsync(Guid memberId, CancellationToken cancellationToken = default);
    Task<List<MemberPackage>> GetViolationSuspendedEntitiesByMemberIdAsync(Guid memberId, CancellationToken cancellationToken = default);
    Task<List<MemberPackage>> GetAllNonTerminalByMemberIdAsync(Guid memberId, CancellationToken cancellationToken = default);
    Task<List<MemberPackageDetailDto>> GetPackagesByMemberIdAsync(Guid memberId, CancellationToken cancellationToken = default);
    Task<MemberPackageDetailDto?> GetMemberPackageDetailDtoAsync(Guid id, CancellationToken cancellationToken = default);
    Task<List<SequentialPackageOptionDto>> GetSequentialPackageOptionsAsync(
        Guid targetMemberId,
        Guid packageId,
        DateOnly todayVn,
        Guid? effectiveTrainerId,
        bool isPtPackage,
        CancellationToken cancellationToken = default);
    Task<MemberPackage?> GetByIdAndMemberIdAsync(Guid id, Guid memberId, CancellationToken cancellationToken = default);
    Task<MemberPackage?> ResolveRenewalTargetAsync(Guid memberId, Guid? requestedPackageId, CancellationToken cancellationToken = default);
    Task<PagedResult<AdminMemberPackageSummaryDto>> GetMemberPackagesPagedAsync(
        string? search,
        string? status,
        int? expiringInDays,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);
    Task<AdminMemberPackageDetailDto?> GetAdminMemberPackageDetailAsync(Guid id, CancellationToken cancellationToken = default);
    Task<string> GenerateNextContractNumberAsync(DateOnly date, CancellationToken cancellationToken = default);
    Task<MemberPackage?> FindOverlappingTargetPackageAsync(
        Guid targetMemberId,
        Guid packageId,
        DateOnly startDate,
        Guid? targetTrainerId,
        bool isPtPackage,
        CancellationToken cancellationToken = default);
}
