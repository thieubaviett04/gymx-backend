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

    public void Approve(Guid approvedBy)
    {
        Status = ScheduleStatus.Approved;
        ApprovedBy = approvedBy;
        ApprovedAt = DateTime.UtcNow;
    }

    public void Reject(Guid rejectedBy, string? reason)
    {
        Status = ScheduleStatus.Rejected;
        RejectedBy = rejectedBy;
        RejectedAt = DateTime.UtcNow;
        RejectionReason = reason;
    }

    public void Cancel()
    {
        Status = ScheduleStatus.Cancelled;
    }
}
