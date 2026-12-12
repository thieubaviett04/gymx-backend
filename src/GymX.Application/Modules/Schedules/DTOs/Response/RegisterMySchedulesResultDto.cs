namespace GymX.Application.Modules.Schedules.DTOs.Response;

public sealed record RegisterMySchedulesResultDto(
    int RegisteredCount,
    List<Guid> ScheduleIds,
    List<string> SkippedReasons);
