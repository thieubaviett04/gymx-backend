using GymX.Domain.Common.Models;
using MediatR;

namespace GymX.Application.Modules.Schedules.Commands.DeleteWorkSchedule;

public record DeleteWorkScheduleCommand(Guid ScheduleId) : IRequest<Result>;
