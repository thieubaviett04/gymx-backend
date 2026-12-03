using GymX.Application.Modules.Members.DTOs.Response;
using GymX.Domain.Common.Models;
using GymX.Domain.Entities.Members;

namespace GymX.Application.Common.Interfaces.Repositories;

public interface IMemberPackageRepository : IGenericRepository<MemberPackage>
{
    Task<MemberPackage?> GetActiveByMemberIdAsync(Guid memberId, CancellationToken cancellationToken = default);
    Task<List<MemberPackageDetailDto>> GetPackagesByMemberIdAsync(Guid memberId, CancellationToken cancellationToken = default);
    Task<MemberPackage?> GetByIdAndMemberIdAsync(Guid id, Guid memberId, CancellationToken cancellationToken = default);
    Task<PagedResult<AdminMemberPackageSummaryDto>> GetMemberPackagesPagedAsync(
        string? search,
        string? status,
        int? expiringInDays,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);
    Task<AdminMemberPackageDetailDto?> GetAdminMemberPackageDetailAsync(Guid id, CancellationToken cancellationToken = default);
    Task<PagedResult<RenewalTicketSummaryDto>> GetRenewalTicketsPagedAsync(string? search, string? status, DateOnly? fromDate, DateOnly? toDate, int page, int pageSize, CancellationToken cancellationToken = default);
    Task<RenewalTicketDetailDto?> GetRenewalTicketDetailAsync(Guid ticketId, CancellationToken cancellationToken = default);
    Task<PagedResult<FreezeTicketSummaryDto>> GetFreezeTicketsPagedAsync(string? search, string? status, DateOnly? fromDate, DateOnly? toDate, int page, int pageSize, CancellationToken cancellationToken = default);
    Task<FreezeTicketDetailDto?> GetFreezeTicketDetailAsync(Guid ticketId, CancellationToken cancellationToken = default);
    Task<PagedResult<TransferTicketSummaryDto>> GetTransferTicketsPagedAsync(string? search, string? status, DateOnly? fromDate, DateOnly? toDate, int page, int pageSize, Guid? memberPackageId = null, CancellationToken cancellationToken = default);
    Task<TransferTicketDetailDto?> GetTransferTicketDetailAsync(Guid ticketId, CancellationToken cancellationToken = default);
    Task<PagedResult<CancellationTicketSummaryDto>> GetCancellationTicketsPagedAsync(string? search, string? status, DateOnly? fromDate, DateOnly? toDate, int page, int pageSize, CancellationToken cancellationToken = default);
    Task<CancellationTicketDetailDto?> GetCancellationTicketDetailAsync(Guid ticketId, CancellationToken cancellationToken = default);
}
