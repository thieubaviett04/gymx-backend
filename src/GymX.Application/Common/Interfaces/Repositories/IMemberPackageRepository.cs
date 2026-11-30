using GymX.Application.Modules.Members.DTOs.Response;
using GymX.Domain.Entities.Members;

namespace GymX.Application.Common.Interfaces.Repositories;

public interface IMemberPackageRepository : IGenericRepository<MemberPackage>
{
    Task<MemberPackage?> GetActiveByMemberIdAsync(Guid memberId, CancellationToken cancellationToken = default);
    Task<List<MemberPackageDetailDto>> GetPackagesByMemberIdAsync(Guid memberId, CancellationToken cancellationToken = default);
    Task<MemberPackage?> GetByIdAndMemberIdAsync(Guid id, Guid memberId, CancellationToken cancellationToken = default);
}
