using GymX.Application.Common.Interfaces.Repositories;
using GymX.Application.Modules.Contracts.DTOs.Response;
using GymX.Domain.Common.Models;
using MediatR;

namespace GymX.Application.Modules.Contracts.Queries.GetMemberPackages;

public sealed class GetMemberPackagesQueryHandler(IMemberPackageRepository memberPackageRepository)
    : IRequestHandler<GetMemberPackagesQuery, Result<List<MemberPackageDetailDto>>>
{
    public async Task<Result<List<MemberPackageDetailDto>>> Handle(
        GetMemberPackagesQuery request,
        CancellationToken cancellationToken)
    {
        var packages = await memberPackageRepository.GetPackagesByMemberIdAsync(request.MemberId, cancellationToken);
        return Result.Success(packages);
    }
}
