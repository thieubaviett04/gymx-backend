using GymX.Application.Modules.MemberViolations.DTOs.Response;
using GymX.Domain.Common.Models;
using GymX.Domain.Entities.Members;

namespace GymX.Application.Common.Interfaces.Repositories;

public interface IMemberViolationRepository : IGenericRepository<MemberViolation>
{
    Task<string> GenerateNextCodeAsync(DateTime date, CancellationToken cancellationToken = default);
    Task<PagedResult<MemberViolationSummaryDto>> GetPagedAsync(
        string? search,
        Guid? memberId,
        string? status,
        DateTime? fromDate,
        DateTime? toDate,
        int pageIndex,
        int pageSize,
        CancellationToken cancellationToken = default);
    Task<MemberViolationDetailDto?> GetDetailByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<MemberViolation?> GetLatestApprovedSuspensionByMemberIdAsync(Guid memberId, CancellationToken cancellationToken = default);
}
