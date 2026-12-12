using GymX.Application.Common.Interfaces.Repositories;
using GymX.Application.Modules.Packages.DTOs.Response;
using GymX.Domain.Common.Models;
using MediatR;

namespace GymX.Application.Modules.Packages.Queries.GetPackageActiveMembers;

public class GetPackageActiveMembersQueryHandler(IPackageRepository packageRepository)
    : IRequestHandler<GetPackageActiveMembersQuery, Result<PagedResult<PackageActiveMemberDto>>>
{
    public async Task<Result<PagedResult<PackageActiveMemberDto>>> Handle(
        GetPackageActiveMembersQuery request,
        CancellationToken cancellationToken)
    {
        var exists = await packageRepository.GetByIdAsync(request.PackageId, cancellationToken);
        if (exists is null || exists.IsDeleted)
        {
            return Result.Failure<PagedResult<PackageActiveMemberDto>>(
                Error.NotFound("Package.NotFound", "Không tìm thấy thông tin gói tập."));
        }

        var pageIndex = Math.Max(1, request.PageIndex);
        var pageSize = Math.Clamp(request.PageSize, 1, 100);

        var paged = await packageRepository.GetPackageActiveMembersPagedAsync(
            request.PackageId,
            pageIndex,
            pageSize,
            cancellationToken);

        return Result.Success(paged);
    }
}
