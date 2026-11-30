using GymX.Application.Common.Interfaces.Repositories;
using GymX.Application.Modules.Members.DTOs.Response;
using GymX.Domain.Common.Models;
using MediatR;

namespace GymX.Application.Modules.Members.Queries.GetMemberCheckins;

public class GetMemberCheckinsQueryHandler(IMemberRepository memberRepository)
    : IRequestHandler<GetMemberCheckinsQuery, Result<PagedResult<MemberCheckinDto>>>
{
    public async Task<Result<PagedResult<MemberCheckinDto>>> Handle(
        GetMemberCheckinsQuery request,
        CancellationToken cancellationToken)
    {
        var pageIndex = request.PageIndex <= 0 ? 1 : request.PageIndex;
        var pageSize = request.PageSize <= 0 ? 20 : (request.PageSize > 100 ? 100 : request.PageSize);

        var result = await memberRepository.GetCheckinHistoryPagedAsync(
            request.MemberId,
            pageIndex,
            pageSize,
            cancellationToken);

        return Result.Success(result);
    }
}
