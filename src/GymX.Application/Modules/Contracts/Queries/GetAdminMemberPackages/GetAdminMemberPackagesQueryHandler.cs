using GymX.Application.Common.Interfaces.Repositories;
using GymX.Application.Modules.Contracts.DTOs.Response;
using GymX.Domain.Common.Models;
using MediatR;

namespace GymX.Application.Modules.Contracts.Queries.GetAdminMemberPackages;

public sealed class GetAdminMemberPackagesQueryHandler(
    IMemberPackageRepository memberPackageRepository)
    : IRequestHandler<GetAdminMemberPackagesQuery, Result<PagedResult<AdminMemberPackageSummaryDto>>>
{
    public async Task<Result<PagedResult<AdminMemberPackageSummaryDto>>> Handle(
        GetAdminMemberPackagesQuery request,
        CancellationToken cancellationToken)
    {
        var safePage = Math.Max(1, request.Page);
        var safePageSize = Math.Clamp(request.PageSize, 1, 100);

        var result = await memberPackageRepository.GetMemberPackagesPagedAsync(
            request.Search,
            request.Status,
            request.ExpiringInDays,
            safePage,
            safePageSize,
            cancellationToken);

        return Result<PagedResult<AdminMemberPackageSummaryDto>>.Success(result);
    }
}
