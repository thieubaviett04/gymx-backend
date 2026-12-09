using GymX.Application.Common.Interfaces.Repositories;
using GymX.Application.Modules.MemberViolations.DTOs.Response;
using GymX.Domain.Common.Models;
using MediatR;

namespace GymX.Application.Modules.MemberViolations.Queries.GetMemberViolations;

public class GetMemberViolationsQueryHandler(IMemberViolationRepository repository)
    : IRequestHandler<GetMemberViolationsQuery, Result<PagedResult<MemberViolationSummaryDto>>>
{
    public async Task<Result<PagedResult<MemberViolationSummaryDto>>> Handle(
        GetMemberViolationsQuery request,
        CancellationToken cancellationToken)
    {
        var pageIndex = request.PageIndex < 1 ? 1 : request.PageIndex;
        var pageSize = request.PageSize < 1 ? 10 : Math.Min(request.PageSize, 100);

        var paged = await repository.GetPagedAsync(
            request.Search,
            request.MemberId,
            request.Status,
            request.FromDate,
            request.ToDate,
            pageIndex,
            pageSize,
            cancellationToken);

        return Result.Success(paged);
    }
}
