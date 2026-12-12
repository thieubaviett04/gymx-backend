using GymX.Application.Modules.Schedules.DTOs.Response;
using GymX.Domain.Common.Models;
using MediatR;

namespace GymX.Application.Modules.Schedules.Commands.CancelMyWorkSchedule;

public record CancelMyWorkScheduleCommand(Guid ScheduleId) : IRequest<Result<WorkScheduleStatusDto>>;
