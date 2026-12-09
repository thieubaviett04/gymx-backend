using GymX.Domain.Common.Models;
using GymX.Domain.Constants;

namespace GymX.Domain.Entities.Attendance;

public class EmployeeAttendanceRecord : EntityAuditBase
{
    public Guid WorkScheduleId { get; private set; }
    public DateTime? CheckInAt { get; private set; }
    public DateTime? CheckOutAt { get; private set; }
    public int LateMinutes { get; private set; }
    public int EarlyLeaveMinutes { get; private set; }
    public string? CheckInMethod { get; private set; }
    public string? CheckOutMethod { get; private set; }
    public string Status { get; private set; } = string.Empty;
    public string? Note { get; private set; }
    public Guid? UpdatedBy { get; private set; }

    protected EmployeeAttendanceRecord() { }

    public static EmployeeAttendanceRecord Create(Guid workScheduleId, string status, string? note = null)
    {
        return new EmployeeAttendanceRecord
        {
            WorkScheduleId = workScheduleId,
            Status = status,
            Note = note,
            LateMinutes = 0,
            EarlyLeaveMinutes = 0
        };
    }
    
    public void MarkCheckIn(DateTime checkInTime, string method, int lateMinutes = 0)
    {
        CheckInAt = checkInTime;
        CheckInMethod = method;
        LateMinutes = lateMinutes;
    }

    public void MarkCheckOut(DateTime checkOutTime, string method, int earlyLeaveMinutes = 0)
    {
        CheckOutAt = checkOutTime;
        CheckOutMethod = method;
        EarlyLeaveMinutes = earlyLeaveMinutes;
    }

    public void UpdateStatus(string status)
    {
        Status = status;
    }

    public void UpdateNote(string? note)
    {
        Note = note;
    }

    public static DateTime CalculateShiftStartUtc(DateOnly workDate, TimeOnly startTime)
        => workDate.ToDateTime(startTime, DateTimeKind.Utc).AddHours(-7);

    public static DateTime CalculateShiftEndUtc(DateOnly workDate, TimeOnly startTime, TimeOnly endTime)
    {
        var effectiveDate = endTime <= startTime ? workDate.AddDays(1) : workDate;
        return effectiveDate.ToDateTime(endTime, DateTimeKind.Utc).AddHours(-7);
    }

    public static int CalculateLateMinutes(DateTime checkInTimeUtc, DateOnly workDate, TimeOnly shiftStartTime)
    {
        var shiftStartUtc = CalculateShiftStartUtc(workDate, shiftStartTime);
        return checkInTimeUtc > shiftStartUtc
            ? Math.Max(0, (int)Math.Floor((checkInTimeUtc - shiftStartUtc).TotalMinutes))
            : 0;
    }

    public static int CalculateEarlyLeaveMinutes(
        DateTime checkOutTimeUtc,
        DateOnly workDate,
        TimeOnly shiftStartTime,
        TimeOnly shiftEndTime)
    {
        var shiftEndUtc = CalculateShiftEndUtc(workDate, shiftStartTime, shiftEndTime);
        return checkOutTimeUtc < shiftEndUtc
            ? Math.Max(0, (int)Math.Floor((shiftEndUtc - checkOutTimeUtc).TotalMinutes))
            : 0;
    }

    public static string ResolveCompletedStatus(int lateMinutes, int earlyLeaveMinutes)
    {
        if (lateMinutes > 0 && earlyLeaveMinutes > 0) return AttendanceStatus.LateAndEarlyLeave;
        if (lateMinutes > 0) return AttendanceStatus.Late;
        if (earlyLeaveMinutes > 0) return AttendanceStatus.EarlyLeave;
        return AttendanceStatus.Present;
    }

    public int RecordCheckIn(DateTime checkInTimeUtc, string method, DateOnly workDate, TimeOnly shiftStartTime)
    {
        var lateMinutes = CalculateLateMinutes(checkInTimeUtc, workDate, shiftStartTime);
        MarkCheckIn(checkInTimeUtc, method, lateMinutes);
        UpdateStatus(AttendanceStatus.MissingCheckOut);
        return lateMinutes;
    }

    public int RecordCheckOut(
        DateTime checkOutTimeUtc,
        string method,
        DateOnly workDate,
        TimeOnly shiftStartTime,
        TimeOnly shiftEndTime)
    {
        var earlyLeaveMinutes = CalculateEarlyLeaveMinutes(checkOutTimeUtc, workDate, shiftStartTime, shiftEndTime);
        MarkCheckOut(checkOutTimeUtc, method, earlyLeaveMinutes);
        UpdateStatus(ResolveCompletedStatus(LateMinutes, earlyLeaveMinutes));
        return earlyLeaveMinutes;
    }
}
