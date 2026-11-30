using GymX.Application.Modules.Schedules.DTOs.Response;
using GymX.Domain.Common.Models;
using MediatR;

namespace GymX.Application.Modules.Schedules.Queries.GetWeeklySchedule;

public record GetWeeklyScheduleQuery(DateOnly WeekStart) : IRequest<Result<WeeklyScheduleGridDto>>;
