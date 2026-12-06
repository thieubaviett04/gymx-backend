namespace GymX.Application.Modules.Schedules.DTOs.Request;

public class ReplaceScheduleEmployeeRequest
{
    public Guid NewEmployeeId { get; set; }
    public string? Note { get; set; }
}
