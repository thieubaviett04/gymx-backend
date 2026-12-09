namespace GymX.Application.Modules.Employees.DTOs.Response;

public class AttendanceCheckResultDto
{
    public string ActionType { get; set; } = string.Empty;
    public double? Confidence { get; set; }
    public string Message { get; set; } = string.Empty;
    public EmployeeCheckinItemDto Record { get; set; } = null!;
}
