using GymX.Application.Common.Interfaces;
using GymX.Application.Common.Interfaces.Repositories;
using GymX.Domain.Common.Models;
using GymX.Domain.Constants;
using MediatR;

namespace GymX.Application.Modules.Schedules.Commands.DeleteWorkSchedule;

public class DeleteWorkScheduleCommandHandler(
    IWorkScheduleRepository workScheduleRepository,
    IEmployeeRepository employeeRepository,
    INotificationService notificationService,
    IUnitOfWork unitOfWork)
    : IRequestHandler<DeleteWorkScheduleCommand, Result>
{
    public async Task<Result> Handle(
        DeleteWorkScheduleCommand command,
        CancellationToken cancellationToken)
    {
        var schedule = await workScheduleRepository.GetByIdAsync(command.ScheduleId, cancellationToken);
        if (schedule is null)
        {
            return Result.Failure(Error.NotFound("Schedule.NotFound", "Không tìm thấy ca làm việc."));
        }

        if (schedule.Status is ScheduleStatus.Completed or ScheduleStatus.Absent)
        {
            return Result.Failure(Error.Conflict("Schedule.InvalidState", "Không thể xóa ca làm việc đã hoàn thành hoặc đã ghi nhận vắng mặt."));
        }

        var hasAttendance = await workScheduleRepository.HasAttendanceRecordAsync(schedule.Id, cancellationToken);
        if (hasAttendance)
        {
            return Result.Failure(Error.Conflict("Schedule.HasAttendance", "Không thể xóa ca làm việc đã có dữ liệu chấm công."));
        }

        workScheduleRepository.Delete(schedule);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        var employee = await employeeRepository.GetByIdAsync(schedule.EmployeeId, cancellationToken);
        var employeeTarget = employee is not null ? $"nhân viên {employee.EmployeeCode}" : "nhân sự";
        await notificationService.NotifyActivityAsync(
            "Xóa ca làm việc",
            $"đã xóa lịch ca ngày {schedule.WorkDate:dd/MM/yyyy} của {employeeTarget}.",
            NotificationType.Schedule,
            additionalRecipientUserIds: employee is not null ? [employee.UserId] : null,
            cancellationToken: cancellationToken);

        return Result.Success();
    }
}
