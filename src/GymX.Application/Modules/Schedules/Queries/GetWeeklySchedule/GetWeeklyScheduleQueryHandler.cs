using GymX.Application.Common.Interfaces.Repositories;
using GymX.Application.Modules.Schedules.DTOs.Response;
using GymX.Domain.Common.Models;
using MediatR;

namespace GymX.Application.Modules.Schedules.Queries.GetWeeklySchedule;

public class GetWeeklyScheduleQueryHandler(IWorkScheduleRepository workScheduleRepository)
    : IRequestHandler<GetWeeklyScheduleQuery, Result<WeeklyScheduleGridDto>>
{
    public async Task<Result<WeeklyScheduleGridDto>> Handle(
        GetWeeklyScheduleQuery request,
        CancellationToken cancellationToken)
    {
        var grid = await workScheduleRepository.GetWeeklyGridAsync(request.WeekStart, request.IncludeCancelled, employeeId: null, cancellationToken);
        return Result.Success(grid);
    }
}
