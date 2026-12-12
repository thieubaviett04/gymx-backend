using GymX.Application.Modules.Members.DTOs.Response;
using GymX.Domain.Common.Models;
using GymX.Domain.Entities.Members;

namespace GymX.Application.Common.Interfaces.Repositories;

public interface IMemberRepository : IGenericRepository<Member>
{
    Task<Member?> GetByUserIdAsync(Guid userId, CancellationToken cancellationToken = default);
    Task<MemberProfileDto?> GetProfileByUserIdAsync(Guid userId, CancellationToken cancellationToken = default);
    Task<string> GenerateNextMemberCodeAsync(CancellationToken cancellationToken = default);
    Task<bool> HasActiveMemberPackageAsync(Guid memberId, CancellationToken cancellationToken = default);
    Task<Member?> GetByMemberCodeAsync(string memberCode, CancellationToken cancellationToken = default);
    Task<List<Member>> GetViolationSuspendedMembersAsync(CancellationToken cancellationToken = default);
    Task<PagedResult<MemberSummaryDto>> GetMembersPagedAsync(
        string? search,
        string? status,
        int pageIndex,
        int pageSize,
        string? customerSource = null,
        string? attendanceLevel = null,
        string? debtStatus = null,
        CancellationToken cancellationToken = default);
    Task<MemberDetailDto?> GetMemberDetailByIdAsync(Guid memberId, CancellationToken cancellationToken = default);
    Task<MemberFaceDetailDto?> GetMemberFaceDetailAsync(Guid memberId, CancellationToken cancellationToken = default);
    Task<PagedResult<MemberCheckinDto>> GetCheckinHistoryPagedAsync(Guid memberId, int pageIndex, int pageSize, CancellationToken cancellationToken = default);
    Task<PagedResult<MemberTransactionDto>> GetTransactionsPagedAsync(Guid memberId, int pageIndex, int pageSize, CancellationToken cancellationToken = default);
}
