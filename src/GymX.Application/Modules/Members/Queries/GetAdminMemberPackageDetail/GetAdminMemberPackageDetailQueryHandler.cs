using GymX.Application.Common.Interfaces.Repositories;
using GymX.Application.Modules.Members.DTOs.Response;
using GymX.Domain.Common.Models;
using MediatR;

namespace GymX.Application.Modules.Members.Queries.GetAdminMemberPackageDetail;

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
            return Result<AdminMemberPackageDetailDto>.Failure(
                Error.NotFound("MemberPackage.NotFound", "Không tìm thấy gói tập / hợp đồng."));
        }

        return Result<AdminMemberPackageDetailDto>.Success(detail);
    }
}

