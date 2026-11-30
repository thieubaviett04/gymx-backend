namespace GymX.Application.Modules.Schedules.DTOs.Response;

public class WeeklyScheduleGridDto
{
    public string WeekStart { get; set; } = string.Empty;
    public string WeekEnd { get; set; } = string.Empty;
    public List<WeekDayDto> Days { get; set; } = [];
}
