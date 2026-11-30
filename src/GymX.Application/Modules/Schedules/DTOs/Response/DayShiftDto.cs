namespace GymX.Application.Modules.Schedules.DTOs.Response;

public class DayShiftDto
{
    public Guid ShiftId { get; set; }
    public string ShiftName { get; set; } = string.Empty;
    public string StartTime { get; set; } = string.Empty;
    public string EndTime { get; set; } = string.Empty;
    public int MaxEmployees { get; set; }
    public List<ScheduleRegistrationDto> Registrations { get; set; } = [];
}
