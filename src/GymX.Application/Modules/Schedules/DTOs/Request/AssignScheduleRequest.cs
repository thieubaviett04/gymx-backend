namespace GymX.Application.Modules.Schedules.DTOs.Request;

public class AssignScheduleRequest
{
    public Guid EmployeeId { get; set; }
    public Guid ShiftId { get; set; }
    public DateOnly WorkDate { get; set; }
    public string? Note { get; set; }
}
