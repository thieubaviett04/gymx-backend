using GymX.Application.Common.Interfaces;
using GymX.Application.Common.Interfaces.Repositories;
using GymX.Application.Modules.Employees.DTOs.Response;
using GymX.Domain.Common.Models;
using GymX.Domain.Constants;
using GymX.Domain.Entities.Attendance;
using GymX.Domain.Entities.Employees;
using GymX.Domain.Entities.Identity;
using GymX.Domain.Errors;

namespace GymX.Infrastructure.Services;

public sealed class AttendanceCheckService(
    IEmployeeRepository employeeRepository,
    INotificationService notificationService,
    IUnitOfWork unitOfWork)
    : IAttendanceCheckService
{
    public async Task<Result<AttendanceCheckResultDto>> ProcessCheckAsync(
        Employee employee,
        User user,
        string method,
        double? confidence = null,
        string? note = null,
        CancellationToken cancellationToken = default)
    {
        var nowUtc = DateTime.UtcNow;
        var nowVn = nowUtc.AddHours(7);
        var todayVn = DateOnly.FromDateTime(nowVn);
        var yesterdayVn = todayVn.AddDays(-1);
        var currentTimeVn = TimeOnly.FromDateTime(nowVn);

        var yesterdaySchedules = await employeeRepository.GetApprovedSchedulesWithAttendanceAsync(
            employee.Id,
            yesterdayVn,
            cancellationToken);

        var overnightOpenEntry = yesterdaySchedules.FirstOrDefault(x =>
            x.Record is not null &&
            x.Record.CheckInAt.HasValue &&
            !x.Record.CheckOutAt.HasValue &&
            x.Shift.EndTime <= x.Shift.StartTime);

        if (overnightOpenEntry.Schedule is not null && overnightOpenEntry.Record is not null)
        {
            var record = overnightOpenEntry.Record;
            var shift = overnightOpenEntry.Shift;
            var earlyLeaveMinutes = record.RecordCheckOut(
                nowUtc,
                method,
                overnightOpenEntry.Schedule.WorkDate,
                shift.StartTime,
                shift.EndTime);

            employeeRepository.UpdateAttendanceRecord(record);
            await unitOfWork.SaveChangesAsync(cancellationToken);

            var updatedDto = await employeeRepository.GetEmployeeCheckinByIdAsync(record.Id, cancellationToken);
            if (updatedDto is null)
            {
                return Result.Failure<AttendanceCheckResultDto>(
                    Error.Failure(AttendanceErrors.ReloadFailed.Code, "Không thể tải lại phiên chấm công sau khi check-out."));
            }

            var message = earlyLeaveMinutes > 0
                ? $"Check-out thành công · {user.FullName} (về sớm {earlyLeaveMinutes}p)"
                : $"Check-out thành công · {user.FullName} ({shift.Name})";

            await notificationService.NotifyActivityAsync(
                "Chấm công ra ca",
                $"đã ghi nhận check-out {shift.Name} của {user.FullName}.",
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

        var schedules = await employeeRepository.GetApprovedSchedulesWithAttendanceAsync(
            employee.Id,
            todayVn,
            cancellationToken);

        if (schedules.Count == 0)
        {
            return Result.Failure<AttendanceCheckResultDto>(
                Error.Validation(
                    AttendanceErrors.NoApprovedShiftToday.Code,
                    $"{user.FullName} chưa có ca được duyệt hôm nay."));
        }

        var openEntry = schedules.FirstOrDefault(x => x.Record is not null && x.Record.CheckInAt.HasValue && !x.Record.CheckOutAt.HasValue);
        if (openEntry.Schedule is not null && openEntry.Record is not null)
        {
            var record = openEntry.Record;
            var shift = openEntry.Shift;
            var earlyLeaveMinutes = record.RecordCheckOut(
                nowUtc,
                method,
                openEntry.Schedule.WorkDate,
                shift.StartTime,
                shift.EndTime);

            employeeRepository.UpdateAttendanceRecord(record);
            await unitOfWork.SaveChangesAsync(cancellationToken);

            var updatedDto = await employeeRepository.GetEmployeeCheckinByIdAsync(record.Id, cancellationToken);
            if (updatedDto is null)
            {
                return Result.Failure<AttendanceCheckResultDto>(
                    Error.Failure(AttendanceErrors.ReloadFailed.Code, "Không thể tải lại phiên chấm công sau khi check-out."));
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

        var pendingEntries = schedules
            .Where(x => x.Record is null || !x.Record.CheckInAt.HasValue)
            .ToList();

        if (pendingEntries.Count == 0)
        {
            return Result.Failure<AttendanceCheckResultDto>(
                Error.Conflict(
                    AttendanceErrors.AlreadyCompletedToday.Code,
                    $"{user.FullName} đã hoàn tất chấm công hôm nay."));
        }

        var selected = PickTargetShiftForCheckIn(pendingEntries, currentTimeVn, nowUtc);
        EmployeeAttendanceRecord targetRecord;
        int lateMinutes;

        if (selected.Record is null)
        {
            targetRecord = EmployeeAttendanceRecord.Create(
                selected.Schedule.Id,
                AttendanceStatus.MissingCheckOut,
                note);
            lateMinutes = targetRecord.RecordCheckIn(nowUtc, method, selected.Schedule.WorkDate, selected.Shift.StartTime);
            await employeeRepository.AddAttendanceRecordAsync(targetRecord, cancellationToken);
        }
        else
        {
            targetRecord = selected.Record;
            lateMinutes = targetRecord.RecordCheckIn(nowUtc, method, selected.Schedule.WorkDate, selected.Shift.StartTime);
            employeeRepository.UpdateAttendanceRecord(targetRecord);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        var createdDto = await employeeRepository.GetEmployeeCheckinByIdAsync(targetRecord.Id, cancellationToken);
        if (createdDto is null)
        {
            return Result.Failure<AttendanceCheckResultDto>(
                Error.Failure(AttendanceErrors.ReloadFailed.Code, "Không thể tải lại phiên chấm công sau khi check-in."));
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
            .OrderBy(x => Math.Abs((EmployeeAttendanceRecord.CalculateShiftStartUtc(x.Schedule.WorkDate, x.Shift.StartTime) - nowUtc).TotalMinutes))
            .First();
    }
}
