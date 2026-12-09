using GymX.Application.Modules.Schedules.DTOs.Response;
using GymX.Domain.Common.Models;
using MediatR;

namespace GymX.Application.Modules.Schedules.Queries.GetMyWeeklySchedule;

public record GetMyWeeklyScheduleQuery(
    DateOnly WeekStart,
    bool IncludeCancelled = false,
    bool AllStaff = false) : IRequest<Result<WeeklyScheduleGridDto>>;
