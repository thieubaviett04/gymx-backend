using GymX.Application.Common.Interfaces.Repositories;
using GymX.Application.Modules.Contracts.DTOs.Response;
using GymX.Domain.Common.Models;
using GymX.Domain.Errors;
using MediatR;

namespace GymX.Application.Modules.Contracts.Queries.GetAdminMemberPackageDetail;

public sealed class GetAdminMemberPackageDetailQueryHandler(
    IMemberPackageRepository memberPackageRepository)
    : IRequestHandler<GetAdminMemberPackageDetailQuery, Result<AdminMemberPackageDetailDto>>
{
    public async Task<Result<AdminMemberPackageDetailDto>> Handle(
        GetAdminMemberPackageDetailQuery request,
        CancellationToken cancellationToken)
    {
        var detail = await memberPackageRepository.GetAdminMemberPackageDetailAsync(request.Id, cancellationToken);
        if (detail is null)
        {
            return Result<AdminMemberPackageDetailDto>.Failure(MemberPackageErrors.NotFound);
        }

        return Result<AdminMemberPackageDetailDto>.Success(detail);
    }
}
