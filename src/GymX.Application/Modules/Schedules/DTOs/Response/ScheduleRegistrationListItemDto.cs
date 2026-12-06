namespace GymX.Application.Modules.Schedules.DTOs.Response;

public class ScheduleRegistrationListItemDto
{
    public Guid ScheduleId { get; set; }
    public Guid EmployeeId { get; set; }
    public string EmployeeName { get; set; } = string.Empty;
    public string? EmployeeCode { get; set; }
    public string? AvatarUrl { get; set; }
    public string Position { get; set; } = string.Empty;
    public Guid ShiftId { get; set; }
    public string ShiftName { get; set; } = string.Empty;
    public string StartTime { get; set; } = string.Empty;
    public string EndTime { get; set; } = string.Empty;
    public int MaxEmployees { get; set; }
    public int ApprovedCountInShift { get; set; }
    public string WorkDate { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public string? RegisteredAt { get; set; }
    public string? ApprovedAt { get; set; }
    public string? RejectedAt { get; set; }
    public string? RejectionReason { get; set; }
    public bool HasAttendance { get; set; }
    public string? CheckInAt { get; set; }
    public string? CheckOutAt { get; set; }
    public int LateMinutes { get; set; }
    public int EarlyLeaveMinutes { get; set; }
    public string? Note { get; set; }
}
