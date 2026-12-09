using GymX.Application.Common.Interfaces;
using GymX.Application.Common.Interfaces.Repositories;
using GymX.Application.Modules.Schedules.DTOs.Response;
using GymX.Domain.Common.Models;
using MediatR;

namespace GymX.Application.Modules.Schedules.Queries.GetMyWeeklySchedule;

public class GetMyWeeklyScheduleQueryHandler(
    ICurrentUserService currentUserService,
    IEmployeeRepository employeeRepository,
    IWorkScheduleRepository workScheduleRepository)
    : IRequestHandler<GetMyWeeklyScheduleQuery, Result<WeeklyScheduleGridDto>>
{
    public async Task<Result<WeeklyScheduleGridDto>> Handle(
        GetMyWeeklyScheduleQuery request,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrEmpty(currentUserService.UserId) || !Guid.TryParse(currentUserService.UserId, out var userId))
        {
            return Result.Failure<WeeklyScheduleGridDto>(
                Error.Unauthorized("Auth.Unauthorized", "Vui lòng đăng nhập để xem lịch làm việc."));
        }

        var employee = await employeeRepository.GetByUserIdAsync(userId, cancellationToken);
        if (employee is null || employee.IsDeleted)
        {
            return Result.Failure<WeeklyScheduleGridDto>(
                Error.NotFound("Employee.NotFound", "Không tìm thấy hồ sơ nhân viên của bạn."));
        }

        var grid = await workScheduleRepository.GetWeeklyGridAsync(
            request.WeekStart,
            request.IncludeCancelled,
            request.AllStaff ? null : employee.Id,
            cancellationToken);

        grid.CurrentEmployeeId = employee.Id;

        return Result.Success(grid);
    }
}
