using GymX.Application.Modules.Schedules.DTOs.Response;
using GymX.Domain.Common.Models;
using MediatR;

namespace GymX.Application.Modules.Schedules.Commands.ApproveWorkSchedule;

public record ApproveWorkScheduleCommand(Guid ScheduleId, Guid ApprovedBy) : IRequest<Result<WorkScheduleStatusDto>>;
