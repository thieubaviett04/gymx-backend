using GymX.Application.Common.Interfaces.Repositories;
using GymX.Application.Modules.Schedules.DTOs.Response;
using GymX.Domain.Common.Models;
using MediatR;

namespace GymX.Application.Modules.Schedules.Queries.GetScheduleRegistrations;

public class GetScheduleRegistrationsQueryHandler(
    IWorkScheduleRepository workScheduleRepository)
    : IRequestHandler<GetScheduleRegistrationsQuery, Result<PagedResult<ScheduleRegistrationListItemDto>>>
{
    public async Task<Result<PagedResult<ScheduleRegistrationListItemDto>>> Handle(
        GetScheduleRegistrationsQuery query,
        CancellationToken cancellationToken)
    {
        var pageIndex = query.PageIndex < 1 ? 1 : query.PageIndex;
        var pageSize = query.PageSize is < 1 or > 100 ? 10 : query.PageSize;

        var result = await workScheduleRepository.GetPagedRegistrationsAsync(
            query.Search,
            query.Status,
            query.Position,
            query.FromDate,
            query.ToDate,
            pageIndex,
            pageSize,
            cancellationToken);

        return Result.Success(result);
    }
}
