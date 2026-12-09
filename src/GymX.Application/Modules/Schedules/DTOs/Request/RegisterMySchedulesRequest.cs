namespace GymX.Application.Modules.Schedules.DTOs.Request;

public sealed record RegisterMyScheduleItemRequest(
    Guid ShiftId,
    DateOnly WorkDate,
    string? Note = null);

public sealed record RegisterMySchedulesRequest(
    List<RegisterMyScheduleItemRequest> Items);
