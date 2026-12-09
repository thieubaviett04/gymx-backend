using GymX.Application.Modules.Schedules.DTOs.Request;
using GymX.Application.Modules.Schedules.DTOs.Response;
using GymX.Domain.Common.Models;
using MediatR;

namespace GymX.Application.Modules.Schedules.Commands.RegisterMyWorkSchedules;

public record RegisterMyWorkSchedulesCommand(
    List<RegisterMyScheduleItemRequest> Items) : IRequest<Result<RegisterMySchedulesResultDto>>;
