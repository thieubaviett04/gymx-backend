using GymX.Application.Modules.Schedules.DTOs.Response;
using GymX.Domain.Common.Models;
using MediatR;

namespace GymX.Application.Modules.Schedules.Commands.BulkApproveWorkSchedules;

public record BulkApproveWorkSchedulesCommand(
    List<Guid> Ids,
    Guid ApprovedBy) : IRequest<Result<BulkApproveResultDto>>;
