namespace GymX.Application.Modules.Schedules.DTOs.Response;

public class WeekDayDto
{
    public string Date { get; set; } = string.Empty;
    public List<DayShiftDto> Shifts { get; set; } = [];
}
