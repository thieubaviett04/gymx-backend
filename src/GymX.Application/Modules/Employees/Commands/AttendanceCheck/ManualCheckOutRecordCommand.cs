using GymX.Application.Common.Interfaces;
using GymX.Application.Common.Interfaces.Repositories;
using GymX.Application.Modules.Employees.DTOs.Response;
using GymX.Domain.Common.Models;
using GymX.Domain.Constants;
using MediatR;

namespace GymX.Application.Modules.Employees.Commands.AttendanceCheck;

public record ManualCheckOutRecordCommand(
    Guid AttendanceId,
    DateTime? CheckOutAtUtc = null,
    string? Note = null) : IRequest<Result<AttendanceCheckResultDto>>;

public class ManualCheckOutRecordCommandHandler(
    IEmployeeRepository employeeRepository,
    INotificationService notificationService,
    IUnitOfWork unitOfWork)
    : IRequestHandler<ManualCheckOutRecordCommand, Result<AttendanceCheckResultDto>>
{
    public async Task<Result<AttendanceCheckResultDto>> Handle(
        ManualCheckOutRecordCommand command,
        CancellationToken cancellationToken)
    {
        var entry = await employeeRepository.GetAttendanceRecordDetailForUpdateAsync(
            command.AttendanceId,
            cancellationToken);

        if (entry is null)
        {
            return Result.Failure<AttendanceCheckResultDto>(
                Error.NotFound("Attendance.NotFound", "Không tìm thấy phiên chấm công."));
        }

        var (record, schedule, shift, employee, user) = entry.Value;

        if (!record.CheckInAt.HasValue)
        {
            return Result.Failure<AttendanceCheckResultDto>(
                Error.Validation("Attendance.NotCheckedInYet", "Phiên chấm công chưa có giờ check-in."));
        }

        if (record.CheckOutAt.HasValue)
        {
            return Result.Failure<AttendanceCheckResultDto>(
                Error.Conflict("Attendance.AlreadyCheckedOut", "Phiên chấm công này đã check-out."));
        }

        var effectiveCheckOutUtc = command.CheckOutAtUtc.HasValue
            ? (command.CheckOutAtUtc.Value.Kind == DateTimeKind.Unspecified
                ? DateTime.SpecifyKind(command.CheckOutAtUtc.Value, DateTimeKind.Utc)
                : command.CheckOutAtUtc.Value.ToUniversalTime())
            : DateTime.UtcNow;

        if (effectiveCheckOutUtc < record.CheckInAt.Value)
        {
            return Result.Failure<AttendanceCheckResultDto>(
                Error.Validation("Attendance.InvalidCheckOutTime", "Giờ check-out không được sớm hơn giờ check-in."));
        }

        var shiftEndUtc = EmployeeAttendanceCheckHelper.GetShiftEndUtc(schedule.WorkDate, shift.StartTime, shift.EndTime);
        var earlyLeaveMinutes = effectiveCheckOutUtc < shiftEndUtc
            ? Math.Max(0, (int)Math.Floor((shiftEndUtc - effectiveCheckOutUtc).TotalMinutes))
            : 0;

        record.MarkCheckOut(effectiveCheckOutUtc, AttendanceMethod.Manual, earlyLeaveMinutes);
        record.UpdateStatus(EmployeeAttendanceCheckHelper.ResolveCompletedStatus(record.LateMinutes, earlyLeaveMinutes));

        if (!string.IsNullOrWhiteSpace(command.Note))
        {
            record.UpdateNote(command.Note.Trim());
        }

        employeeRepository.UpdateAttendanceRecord(record);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        var updatedDto = await employeeRepository.GetEmployeeCheckinByIdAsync(record.Id, cancellationToken);
        if (updatedDto is null)
        {
            return Result.Failure<AttendanceCheckResultDto>(
                Error.Failure("Attendance.ReloadFailed", "Không thể tải lại phiên chấm công sau khi check-out."));
        }

        var message = earlyLeaveMinutes > 0
            ? $"Check-out thủ công · {user.FullName} (về sớm {earlyLeaveMinutes}p)"
            : $"Check-out thủ công · {user.FullName} ({shift.Name})";

        await notificationService.NotifyActivityAsync(
            "Chấm công ra ca thủ công",
            $"đã ghi nhận check-out thủ công {shift.Name} cho {user.FullName} ({employee.EmployeeCode}).",
            NotificationType.Schedule,
            cancellationToken: cancellationToken);

        return Result.Success(new AttendanceCheckResultDto
        {
            ActionType = "CHECK_OUT",
            Confidence = null,
            Message = message,
            Record = updatedDto,
        });
    }
}
