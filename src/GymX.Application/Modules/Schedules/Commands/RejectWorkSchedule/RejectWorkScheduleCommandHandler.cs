using GymX.Application.Common.Interfaces;
using GymX.Application.Common.Interfaces.Repositories;
using GymX.Application.Modules.Schedules.DTOs.Response;
using GymX.Domain.Common.Models;
using GymX.Domain.Constants;
using MediatR;

namespace GymX.Application.Modules.Schedules.Commands.RejectWorkSchedule;

public class RejectWorkScheduleCommandHandler(
    IWorkScheduleRepository workScheduleRepository,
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

        if (schedule.Status == ScheduleStatus.Approved)
        {
            schedule.Cancel(command.RejectedBy, command.Reason);
        }
        else
        {
            schedule.Reject(command.RejectedBy, command.Reason);
        }
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(new WorkScheduleStatusDto
        {
            Id = schedule.Id,
            Status = schedule.Status
        });
    }
}
