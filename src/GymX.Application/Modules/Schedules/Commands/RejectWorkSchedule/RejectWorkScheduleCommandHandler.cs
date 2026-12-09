using GymX.Application.Common.Interfaces;
using GymX.Application.Common.Interfaces.Repositories;
using GymX.Application.Modules.Schedules.DTOs.Response;
using GymX.Domain.Common.Models;
using GymX.Domain.Constants;
using GymX.Domain.Errors;
using MediatR;

namespace GymX.Application.Modules.Schedules.Commands.RejectWorkSchedule;

public class RejectWorkScheduleCommandHandler(
    IWorkScheduleRepository workScheduleRepository,
    IEmployeeRepository employeeRepository,
    INotificationService notificationService,
    IUnitOfWork unitOfWork)
    : IRequestHandler<RejectWorkScheduleCommand, Result<WorkScheduleStatusDto>>
{
    public async Task<Result<WorkScheduleStatusDto>> Handle(
        RejectWorkScheduleCommand command,
        CancellationToken cancellationToken)
    {
        var schedule = await workScheduleRepository.GetByIdAsync(command.ScheduleId, cancellationToken);
        if (schedule is null)
        {
            return Result.Failure<WorkScheduleStatusDto>(
                Error.NotFound("Schedule.NotFound", "Không tìm thấy ca làm việc."));
        }

        if (schedule.Status == ScheduleStatus.Rejected)
        {
            return Result.Failure<WorkScheduleStatusDto>(
                Error.Conflict("Schedule.AlreadyRejected", "Ca làm việc này đã được từ chối trước đó."));
        }

        if (schedule.Status is not (ScheduleStatus.Registered or ScheduleStatus.Approved))
        {
            return Result.Failure<WorkScheduleStatusDto>(
                Error.Conflict("Schedule.InvalidState", "Chỉ có thể từ chối hoặc hủy duyệt ca đang chờ duyệt hoặc đã duyệt."));
        }

        var hasAttendance = await workScheduleRepository.HasAttendanceRecordAsync(schedule.Id, cancellationToken);
        if (hasAttendance)
        {
            return Result.Failure<WorkScheduleStatusDto>(
                Error.Conflict("Schedule.HasAttendance", "Nhân viên đã chấm công cho ca này, không thể hủy duyệt."));
        }

        var vnToday = DateOnly.FromDateTime(DateTime.UtcNow.AddHours(7));
        if (schedule.Status == ScheduleStatus.Approved && schedule.WorkDate < vnToday)
        {
            return Result.Failure<WorkScheduleStatusDto>(
                Error.Conflict("Schedule.PastDate", "Không thể hủy duyệt ca làm việc ở ngày trong quá khứ."));
        }

        var wasApproved = schedule.Status == ScheduleStatus.Approved;
        if (wasApproved)
        {
            schedule.Cancel(command.RejectedBy, command.Reason);
        }
        else
        {
            schedule.Reject(command.RejectedBy, command.Reason);
        }
        await unitOfWork.SaveChangesAsync(cancellationToken);

        var employee = await employeeRepository.GetByIdAsync(schedule.EmployeeId, cancellationToken);
        var reasonSuffix = string.IsNullOrWhiteSpace(command.Reason) ? string.Empty : $" (Lý do: {command.Reason.Trim()})";
        var employeeTarget = employee is not null ? $"nhân viên {employee.EmployeeCode}" : "nhân sự";
        await notificationService.NotifyActivityAsync(
            wasApproved ? "Hủy duyệt ca làm việc" : "Từ chối ca làm việc",
            $"{(wasApproved ? "đã hủy duyệt" : "đã từ chối")} ca làm ngày {schedule.WorkDate:dd/MM/yyyy} của {employeeTarget}{reasonSuffix}.",
            NotificationType.Schedule,
            additionalRecipientUserIds: employee is not null ? [employee.UserId] : null,
            cancellationToken: cancellationToken);

        var dto = await workScheduleRepository.GetStatusDtoByIdAsync(schedule.Id, cancellationToken);
        return dto is null
            ? Result.Failure<WorkScheduleStatusDto>(ScheduleErrors.NotFound)
            : Result.Success(dto);
    }
}
