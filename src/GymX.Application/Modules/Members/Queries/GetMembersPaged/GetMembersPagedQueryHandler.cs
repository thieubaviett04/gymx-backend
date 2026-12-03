using GymX.Application.Common.Interfaces.Repositories;
using GymX.Application.Modules.Members.DTOs.Response;
using GymX.Domain.Common.Models;
using MediatR;

namespace GymX.Application.Modules.Members.Queries.GetMembersPaged;

public class GetMembersPagedQueryHandler(IMemberRepository memberRepository)
    : IRequestHandler<GetMembersPagedQuery, Result<PagedResult<MemberSummaryDto>>>
{
    public async Task<Result<PagedResult<MemberSummaryDto>>> Handle(
        GetMembersPagedQuery request,
        CancellationToken cancellationToken)
    {
        var result = await memberRepository.GetMembersPagedAsync(
            request.Search,
            request.Status,
            request.PageIndex,
            request.PageSize,
            request.CustomerSource,
            request.AttendanceLevel,
            request.DebtStatus,
            cancellationToken);

        return Result.Success(result);
    }
}
