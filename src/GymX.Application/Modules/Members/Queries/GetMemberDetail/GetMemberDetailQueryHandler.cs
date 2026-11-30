using GymX.Application.Common.Interfaces.Repositories;
using GymX.Application.Modules.Members.DTOs.Response;
using GymX.Domain.Common.Models;
using MediatR;

namespace GymX.Application.Modules.Members.Queries.GetMemberDetail;

public class GetMemberDetailQueryHandler(IMemberRepository memberRepository)
    : IRequestHandler<GetMemberDetailQuery, Result<MemberDetailDto>>
{
    public async Task<Result<MemberDetailDto>> Handle(
        GetMemberDetailQuery request,
        CancellationToken cancellationToken)
    {
        var detail = await memberRepository.GetMemberDetailByIdAsync(request.MemberId, cancellationToken);
        if (detail is null)
        {
            return Result.Failure<MemberDetailDto>(
                Error.NotFound("Member.NotFound", "Không tìm thấy thông tin hội viên."));
        }

        return Result.Success(detail);
    }
}
