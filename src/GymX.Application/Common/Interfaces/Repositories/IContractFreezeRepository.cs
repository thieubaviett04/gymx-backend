using GymX.Application.Modules.ContractFreezes.DTOs.Response;
using GymX.Domain.Common.Models;
using GymX.Domain.Entities.Members;

namespace GymX.Application.Common.Interfaces.Repositories;

public interface IContractFreezeRepository : IGenericRepository<MemberPackageFreezeHistory>
{
    Task<PagedResult<FreezeTicketSummaryDto>> GetFreezeTicketsPagedAsync(
        string? search,
        string? status,
        DateOnly? fromDate,
        DateOnly? toDate,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);
    Task<FreezeTicketDetailDto?> GetFreezeTicketDetailAsync(Guid ticketId, CancellationToken cancellationToken = default);
    Task<string> GenerateNextFreezeTicketCodeAsync(DateOnly date, CancellationToken cancellationToken = default);
    Task<List<MemberPackageFreezeHistory>> GetOpenByPackageIdAsync(Guid memberPackageId, CancellationToken cancellationToken = default);
    Task<List<MemberPackageFreezeHistory>> GetPendingOrScheduledByPackageIdAsync(Guid memberPackageId, CancellationToken cancellationToken = default);
    Task<MemberPackageFreezeHistory?> GetLatestActiveByPackageIdAsync(Guid memberPackageId, CancellationToken cancellationToken = default);
    Task<MemberPackageFreezeHistory?> GetLatestAutoCancelledByPackageIdAsync(Guid memberPackageId, string cancelReason, CancellationToken cancellationToken = default);
    Task<int> CountByPackageIdAsync(Guid memberPackageId, CancellationToken cancellationToken = default);
}
