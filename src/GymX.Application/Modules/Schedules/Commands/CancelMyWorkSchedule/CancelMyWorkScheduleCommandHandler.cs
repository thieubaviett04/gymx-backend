using GymX.Application.Common.Interfaces;
using GymX.Application.Common.Interfaces.Repositories;
using GymX.Application.Modules.Schedules.DTOs.Response;
using GymX.Domain.Common.Models;
using GymX.Domain.Constants;
using GymX.Domain.Errors;
using MediatR;

namespace GymX.Application.Modules.Schedules.Commands.CancelMyWorkSchedule;

public class CancelMyWorkScheduleCommandHandler(
    ICurrentUserService currentUserService,
    IEmployeeRepository employeeRepository,
    IWorkScheduleRepository workScheduleRepository,
    IUnitOfWork unitOfWork)
    : IRequestHandler<CancelMyWorkScheduleCommand, Result<WorkScheduleStatusDto>>
{
    public async Task<Result<WorkScheduleStatusDto>> Handle(
        CancelMyWorkScheduleCommand command,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrEmpty(currentUserService.UserId) || !Guid.TryParse(currentUserService.UserId, out var userId))
        {
            return Result.Failure<WorkScheduleStatusDto>(
                Error.Unauthorized("Auth.Unauthorized", "Vui lòng đăng nhập để thực hiện thao tác này."));
        }

        var employee = await employeeRepository.GetByUserIdAsync(userId, cancellationToken);
        if (employee is null || employee.IsDeleted)
        {
            return Result.Failure<WorkScheduleStatusDto>(
                Error.NotFound("Employee.NotFound", "Không tìm thấy hồ sơ nhân viên của bạn."));
        }

        var schedule = await workScheduleRepository.GetByIdAsync(command.ScheduleId, cancellationToken);
        if (schedule is null || schedule.EmployeeId != employee.Id)
        {
            return Result.Failure<WorkScheduleStatusDto>(
                Error.NotFound("Schedule.NotFound", "Không tìm thấy ca làm việc của bạn."));
        }

        if (schedule.Status != ScheduleStatus.Registered)
        {
            return Result.Failure<WorkScheduleStatusDto>(
                Error.Conflict("Schedule.CannotSelfCancel", "Chỉ có thể tự hủy các ca đang ở trạng thái chờ duyệt."));
        }

        var hasAttendance = await workScheduleRepository.HasAttendanceRecordAsync(schedule.Id, cancellationToken);
        if (hasAttendance)
        {
            return Result.Failure<WorkScheduleStatusDto>(
                Error.Conflict("Schedule.HasAttendance", "Ca làm việc đã có dữ liệu chấm công, không thể hủy."));
        }

        schedule.Cancel();
        await unitOfWork.SaveChangesAsync(cancellationToken);

        var dto = await workScheduleRepository.GetStatusDtoByIdAsync(schedule.Id, cancellationToken);
        return dto is null
            ? Result.Failure<WorkScheduleStatusDto>(ScheduleErrors.NotFound)
            : Result.Success(dto);
    }
}
