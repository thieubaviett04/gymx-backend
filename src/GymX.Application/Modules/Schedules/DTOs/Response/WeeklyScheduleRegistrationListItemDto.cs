namespace GymX.Application.Modules.Schedules.DTOs.Response;

public class WeeklyScheduleRegistrationListItemDto
{
    public Guid RepresentativeScheduleId { get; set; }
    public Guid EmployeeId { get; set; }
    public string EmployeeName { get; set; } = string.Empty;
    public string? EmployeeCode { get; set; }
    public string? AvatarUrl { get; set; }
    public string Position { get; set; } = string.Empty;
    public string WeekStart { get; set; } = string.Empty;
    public string WeekEnd { get; set; } = string.Empty;
    public int TotalShifts { get; set; }
    public int PendingCount { get; set; }
    public int ApprovedCount { get; set; }
    public int RejectedCount { get; set; }
    public int CancelledCount { get; set; }
    public string ShiftSummary { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public string? SubmittedAt { get; set; }
}
