using GymX.Application.Common.Interfaces;
using GymX.Application.Common.Interfaces.Repositories;
using GymX.Application.Modules.Employees.DTOs.Response;
using GymX.Domain.Common.Models;
using GymX.Domain.Constants;
using GymX.Domain.Entities.Attendance;
using GymX.Domain.Entities.Employees;
using GymX.Domain.Entities.Identity;

namespace GymX.Application.Modules.Employees.Commands.AttendanceCheck;

internal static class EmployeeAttendanceCheckHelper
{
    public static async Task<Result<AttendanceCheckResultDto>> ProcessCheckAsync(
        Employee employee,
        User user,
        string method,
        IEmployeeRepository employeeRepository,
        IUnitOfWork unitOfWork,
        INotificationService notificationService,
        double? confidence = null,
        string? note = null,
        CancellationToken cancellationToken = default)
    {
        var nowUtc = DateTime.UtcNow;
        var nowVn = nowUtc.AddHours(7);
        var todayVn = DateOnly.FromDateTime(nowVn);
        var currentTimeVn = TimeOnly.FromDateTime(nowVn);

        var schedules = await employeeRepository.GetApprovedSchedulesWithAttendanceAsync(
            employee.Id,
            todayVn,
            cancellationToken);

        if (schedules.Count == 0)
        {
            return Result.Failure<AttendanceCheckResultDto>(
                Error.Validation(
                    "Attendance.NoApprovedShiftToday",
                    $"{user.FullName} chưa có ca được duyệt hôm nay."));
        }

        // Ưu tiên phiên đã check-in nhưng chưa check-out trong ngày hôm nay -> thực hiện CHECK_OUT
        var openEntry = schedules.FirstOrDefault(x => x.Record is not null && x.Record.CheckInAt.HasValue && !x.Record.CheckOutAt.HasValue);
        if (openEntry.Schedule is not null && openEntry.Record is not null)
        {
            var record = openEntry.Record;
            var shift = openEntry.Shift;

            var shiftEndUtc = GetShiftEndUtc(openEntry.Schedule.WorkDate, shift.StartTime, shift.EndTime);
            var earlyLeaveMinutes = nowUtc < shiftEndUtc
                ? Math.Max(0, (int)Math.Floor((shiftEndUtc - nowUtc).TotalMinutes))
                : 0;

            record.MarkCheckOut(nowUtc, method, earlyLeaveMinutes);
            record.UpdateStatus(ResolveCompletedStatus(record.LateMinutes, earlyLeaveMinutes));

            employeeRepository.UpdateAttendanceRecord(record);
            await unitOfWork.SaveChangesAsync(cancellationToken);

            var updatedDto = await employeeRepository.GetEmployeeCheckinByIdAsync(record.Id, cancellationToken);
            if (updatedDto is null)
            {
                return Result.Failure<AttendanceCheckResultDto>(
                    Error.Failure("Attendance.ReloadFailed", "Không thể tải lại phiên chấm công sau khi check-out."));
            }

            var message = earlyLeaveMinutes > 0
                ? $"Check-out thành công · {user.FullName} (về sớm {earlyLeaveMinutes}p)"
                : $"Check-out thành công · {user.FullName} ({shift.Name})";

            await notificationService.NotifyActivityAsync(
                "Chấm công ra ca",
                $"đã ghi nhận check-out {shift.Name} của {user.FullName} ({employee.EmployeeCode}).",
                NotificationType.Schedule,
                cancellationToken: cancellationToken);

            return Result.Success(new AttendanceCheckResultDto
            {
                ActionType = "CHECK_OUT",
                Confidence = confidence,
                Message = message,
                Record = updatedDto,
            });
        }

        // Tìm ca đã duyệt chưa check-in để thực hiện CHECK_IN
        var pendingEntries = schedules
            .Where(x => x.Record is null || !x.Record.CheckInAt.HasValue)
            .ToList();

        if (pendingEntries.Count == 0)
        {
            return Result.Failure<AttendanceCheckResultDto>(
                Error.Conflict(
                    "Attendance.AlreadyCompletedToday",
                    $"{user.FullName} đã hoàn tất chấm công hôm nay."));
        }

        var selected = PickTargetShiftForCheckIn(pendingEntries, currentTimeVn, nowUtc);
        var shiftStartUtc = GetShiftStartUtc(selected.Schedule.WorkDate, selected.Shift.StartTime);
        var lateMinutes = nowUtc > shiftStartUtc
            ? Math.Max(0, (int)Math.Floor((nowUtc - shiftStartUtc).TotalMinutes))
            : 0;

        EmployeeAttendanceRecord targetRecord;
        if (selected.Record is null)
        {
            targetRecord = EmployeeAttendanceRecord.Create(
                selected.Schedule.Id,
                AttendanceStatus.MissingCheckOut,
                note);
            targetRecord.MarkCheckIn(nowUtc, method, lateMinutes);
            await employeeRepository.AddAttendanceRecordAsync(targetRecord, cancellationToken);
        }
        else
        {
            targetRecord = selected.Record;
            targetRecord.MarkCheckIn(nowUtc, method, lateMinutes);
            targetRecord.UpdateStatus(AttendanceStatus.MissingCheckOut);
            employeeRepository.UpdateAttendanceRecord(targetRecord);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        var createdDto = await employeeRepository.GetEmployeeCheckinByIdAsync(targetRecord.Id, cancellationToken);
        if (createdDto is null)
        {
            return Result.Failure<AttendanceCheckResultDto>(
                Error.Failure("Attendance.ReloadFailed", "Không thể tải lại phiên chấm công sau khi check-in."));
        }

        var checkInMessage = lateMinutes > 0
            ? $"Check-in thành công · {user.FullName} (đi muộn {lateMinutes}p)"
            : $"Check-in thành công · {user.FullName} ({selected.Shift.Name})";

        await notificationService.NotifyActivityAsync(
            "Chấm công vào ca",
            $"đã ghi nhận check-in {selected.Shift.Name} của {user.FullName} ({employee.EmployeeCode}).",
            NotificationType.Schedule,
            cancellationToken: cancellationToken);

        return Result.Success(new AttendanceCheckResultDto
        {
            ActionType = "CHECK_IN",
            Confidence = confidence,
            Message = checkInMessage,
            Record = createdDto,
        });
    }

    private static (EmployeeWorkSchedule Schedule, ShiftDefinition Shift, EmployeeAttendanceRecord? Record) PickTargetShiftForCheckIn(
        List<(EmployeeWorkSchedule Schedule, ShiftDefinition Shift, EmployeeAttendanceRecord? Record)> candidates,
        TimeOnly currentTimeVn,
        DateTime nowUtc)
    {
        var activeWindowMatch = candidates.FirstOrDefault(x =>
        {
            var earliestWindow = x.Shift.StartTime.AddHours(-2);
            if (x.Shift.EndTime > x.Shift.StartTime)
            {
                return currentTimeVn >= earliestWindow && currentTimeVn <= x.Shift.EndTime;
            }
            return currentTimeVn >= earliestWindow || currentTimeVn <= x.Shift.EndTime;
        });

        if (activeWindowMatch.Schedule is not null)
        {
            return activeWindowMatch;
        }

        return candidates
            .OrderBy(x => Math.Abs((GetShiftStartUtc(x.Schedule.WorkDate, x.Shift.StartTime) - nowUtc).TotalMinutes))
            .First();
    }

    internal static DateTime GetShiftStartUtc(DateOnly workDate, TimeOnly startTime)
        => workDate.ToDateTime(startTime, DateTimeKind.Utc).AddHours(-7);

    internal static DateTime GetShiftEndUtc(DateOnly workDate, TimeOnly startTime, TimeOnly endTime)
    {
        var effectiveDate = endTime <= startTime ? workDate.AddDays(1) : workDate;
        return effectiveDate.ToDateTime(endTime, DateTimeKind.Utc).AddHours(-7);
    }

    internal static string ResolveCompletedStatus(int lateMinutes, int earlyLeaveMinutes)
    {
        if (lateMinutes > 0 && earlyLeaveMinutes > 0) return AttendanceStatus.LateAndEarlyLeave;
        if (lateMinutes > 0) return AttendanceStatus.Late;
        if (earlyLeaveMinutes > 0) return AttendanceStatus.EarlyLeave;
        return AttendanceStatus.Present;
    }
}
