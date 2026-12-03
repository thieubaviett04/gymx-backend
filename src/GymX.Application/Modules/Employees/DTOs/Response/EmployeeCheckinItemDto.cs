namespace GymX.Application.Modules.Employees.DTOs.Response;

public class EmployeeCheckinItemDto
{
    public Guid Id { get; set; }
    public DateOnly WorkDate { get; set; }
    public string ShiftName { get; set; } = string.Empty;
    public DateTime? CheckInAt { get; set; }
    public DateTime? CheckOutAt { get; set; }
    public string? CheckInMethod { get; set; }
    public string? CheckOutMethod { get; set; }
    public int LateMinutes { get; set; }
    public int EarlyLeaveMinutes { get; set; }
    public string Status { get; set; } = string.Empty;
    public string? Note { get; set; }
}
