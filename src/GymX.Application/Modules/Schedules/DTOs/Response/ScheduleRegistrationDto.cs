namespace GymX.Application.Modules.Schedules.DTOs.Response;

public class ScheduleRegistrationDto
{
    public Guid ScheduleId { get; set; }
    public Guid EmployeeId { get; set; }
    public string EmployeeName { get; set; } = string.Empty;
    public string? EmployeeCode { get; set; }
    public string? AvatarUrl { get; set; }
    public string Position { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public string? RegisteredAt { get; set; }
    public string? Note { get; set; }
}
