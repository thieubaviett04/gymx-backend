using GymX.Domain.Common.Models;
using GymX.Domain.Constants;

namespace GymX.Domain.Entities.Attendance;

public class EmployeeWorkSchedule : EntityAuditBase
{
    public Guid EmployeeId { get; private set; }
    public Guid ShiftId { get; private set; }
    public DateOnly WorkDate { get; private set; }
    public string Status { get; private set; } = ScheduleStatus.Registered;
    public DateTime RegisteredAt { get; private set; }
    public Guid? ApprovedBy { get; private set; }
    public DateTime? ApprovedAt { get; private set; }
    public Guid? RejectedBy { get; private set; }
    public DateTime? RejectedAt { get; private set; }
    public string? RejectionReason { get; private set; }
    public string? Note { get; private set; }

    protected EmployeeWorkSchedule() { }

    public static EmployeeWorkSchedule Create(Guid employeeId, Guid shiftId, DateOnly workDate, string? note = null)
    {
        return new EmployeeWorkSchedule
        {
            EmployeeId = employeeId,
            ShiftId = shiftId,
            WorkDate = workDate,
            Status = ScheduleStatus.Registered,
            RegisteredAt = DateTime.UtcNow,
            Note = note
        };
    }

    public static EmployeeWorkSchedule CreateApproved(Guid employeeId, Guid shiftId, DateOnly workDate, Guid approvedBy, string? note = null)
    {
        var nowUtc = DateTime.UtcNow;
        return new EmployeeWorkSchedule
        {
            EmployeeId = employeeId,
            ShiftId = shiftId,
            WorkDate = workDate,
            Status = ScheduleStatus.Approved,
            RegisteredAt = nowUtc,
            ApprovedBy = approvedBy == Guid.Empty ? null : approvedBy,
            ApprovedAt = nowUtc,
            Note = note
        };
    }

    public void Approve(Guid approvedBy)
    {
        Status = ScheduleStatus.Approved;
        ApprovedBy = approvedBy == Guid.Empty ? null : approvedBy;
        ApprovedAt = DateTime.UtcNow;
        RejectedBy = null;
        RejectedAt = null;
        RejectionReason = null;
    }

    public void ReopenAsRegistered(string? note = null)
    {
        Status = ScheduleStatus.Registered;
        RegisteredAt = DateTime.UtcNow;
        ApprovedBy = null;
        ApprovedAt = null;
        RejectedBy = null;
        RejectedAt = null;
        RejectionReason = null;
        Note = note;
    }

    public void ReopenAsApproved(Guid approvedBy, string? note = null)
    {
        var nowUtc = DateTime.UtcNow;
        Status = ScheduleStatus.Approved;
        RegisteredAt = nowUtc;
        ApprovedBy = approvedBy == Guid.Empty ? null : approvedBy;
        ApprovedAt = nowUtc;
        RejectedBy = null;
        RejectedAt = null;
        RejectionReason = null;
        Note = note;
    }

    public void Reject(Guid rejectedBy, string? reason)
    {
        Status = ScheduleStatus.Rejected;
        RejectedBy = rejectedBy == Guid.Empty ? null : rejectedBy;
        RejectedAt = DateTime.UtcNow;
        RejectionReason = reason;
    }

    public void Cancel()
    {
        Status = ScheduleStatus.Cancelled;
    }

    public void Cancel(Guid cancelledBy, string? reason)
    {
        Status = ScheduleStatus.Cancelled;
        RejectedBy = cancelledBy == Guid.Empty ? null : cancelledBy;
        RejectedAt = DateTime.UtcNow;
        RejectionReason = reason;
    }
}
