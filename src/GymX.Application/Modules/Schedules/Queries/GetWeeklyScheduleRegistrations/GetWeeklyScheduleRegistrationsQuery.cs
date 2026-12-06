using GymX.Application.Modules.Schedules.DTOs.Response;
using GymX.Domain.Common.Models;
using MediatR;

namespace GymX.Application.Modules.Schedules.Queries.GetWeeklyScheduleRegistrations;

public record GetWeeklyScheduleRegistrationsQuery(
    string? Search,
    string? Status,
    string? Position,
    DateOnly? FromDate,
    DateOnly? ToDate,
    int PageIndex = 1,
    int PageSize = 10) : IRequest<Result<PagedResult<WeeklyScheduleRegistrationListItemDto>>>;
