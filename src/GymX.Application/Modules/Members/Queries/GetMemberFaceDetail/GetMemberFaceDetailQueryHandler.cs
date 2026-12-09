using GymX.Application.Common.Interfaces.Repositories;
using GymX.Application.Modules.Members.DTOs.Response;
using GymX.Domain.Common.Models;
using GymX.Domain.Errors;
using MediatR;

namespace GymX.Application.Modules.Members.Queries.GetMemberFaceDetail;

public class GetMemberFaceDetailQueryHandler(IMemberRepository memberRepository)
    : IRequestHandler<GetMemberFaceDetailQuery, Result<MemberFaceDetailDto>>
{
    public async Task<Result<MemberFaceDetailDto>> Handle(
        GetMemberFaceDetailQuery query,
        CancellationToken cancellationToken)
    {
        var dto = await memberRepository.GetMemberFaceDetailAsync(query.MemberId, cancellationToken);
        return dto is null
            ? Result.Failure<MemberFaceDetailDto>(MemberErrors.NotFound)
            : Result.Success(dto);
    }
}
