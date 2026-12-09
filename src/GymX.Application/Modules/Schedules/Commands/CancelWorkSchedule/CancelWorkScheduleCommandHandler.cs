using GymX.Application.Common.Interfaces;
using GymX.Application.Common.Interfaces.Repositories;
using GymX.Application.Modules.Schedules.DTOs.Response;
using GymX.Domain.Common.Models;
using GymX.Domain.Constants;
using GymX.Domain.Errors;
using MediatR;

namespace GymX.Application.Modules.Schedules.Commands.CancelWorkSchedule;

public class CancelWorkScheduleCommandHandler(
    IWorkScheduleRepository workScheduleRepository,
    IEmployeeRepository employeeRepository,
    INotificationService notificationService,
    IUnitOfWork unitOfWork)
    : IRequestHandler<CancelWorkScheduleCommand, Result<WorkScheduleStatusDto>>
{
    public async Task<Result<WorkScheduleStatusDto>> Handle(
        CancelWorkScheduleCommand command,
        CancellationToken cancellationToken)
    {
        var schedule = await workScheduleRepository.GetByIdAsync(command.ScheduleId, cancellationToken);
        if (schedule is null)
        {
            return Result.Failure<WorkScheduleStatusDto>(
                Error.NotFound("Schedule.NotFound", "Không tìm thấy ca làm việc."));
        }

        if (schedule.Status == ScheduleStatus.Cancelled)
        {
            return Result.Failure<WorkScheduleStatusDto>(
                Error.Conflict("Schedule.AlreadyCancelled", "Ca làm việc này đã được hủy trước đó."));
        }

        if (schedule.Status is ScheduleStatus.Completed or ScheduleStatus.Absent)
        {
            return Result.Failure<WorkScheduleStatusDto>(
                Error.Conflict("Schedule.InvalidState", "Không thể hủy ca làm việc đã hoàn thành hoặc đã ghi nhận vắng mặt."));
        }

        var hasAttendance = await workScheduleRepository.HasAttendanceRecordAsync(schedule.Id, cancellationToken);
        if (hasAttendance)
        {
            return Result.Failure<WorkScheduleStatusDto>(
                Error.Conflict("Schedule.HasAttendance", "Nhân viên đã chấm công cho ca này, không thể hủy."));
        }

        var vnToday = DateOnly.FromDateTime(DateTime.UtcNow.AddHours(7));
        if (schedule.Status == ScheduleStatus.Approved && schedule.WorkDate < vnToday)
        {
            return Result.Failure<WorkScheduleStatusDto>(
                Error.Conflict("Schedule.PastDate", "Không thể hủy ca làm việc đã duyệt ở ngày trong quá khứ."));
        }

        schedule.Cancel();
        await unitOfWork.SaveChangesAsync(cancellationToken);

        var employee = await employeeRepository.GetByIdAsync(schedule.EmployeeId, cancellationToken);
        var employeeTarget = employee is not null ? $"nhân viên {employee.EmployeeCode}" : "nhân sự";
        await notificationService.NotifyActivityAsync(
            "Hủy ca làm việc",
            $"đã hủy ca làm việc ngày {schedule.WorkDate:dd/MM/yyyy} của {employeeTarget}.",
            NotificationType.Schedule,
            additionalRecipientUserIds: employee is not null ? [employee.UserId] : null,
            cancellationToken: cancellationToken);

        var dto = await workScheduleRepository.GetStatusDtoByIdAsync(schedule.Id, cancellationToken);
        return dto is null
            ? Result.Failure<WorkScheduleStatusDto>(ScheduleErrors.NotFound)
            : Result.Success(dto);
    }
}
