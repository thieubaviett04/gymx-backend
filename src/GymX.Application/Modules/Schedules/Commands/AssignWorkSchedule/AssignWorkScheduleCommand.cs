using GymX.Application.Modules.Schedules.DTOs.Request;
using GymX.Domain.Common.Models;
using MediatR;

namespace GymX.Application.Modules.Schedules.Commands.AssignWorkSchedule;

public record AssignWorkScheduleCommand(
    Guid EmployeeId,
    Guid ShiftId,
    DateOnly WorkDate,
    Guid ApprovedBy,
    string? Note = null) : IRequest<Result<Guid>>
{
    public static AssignWorkScheduleCommand FromRequest(AssignScheduleRequest req, Guid approvedBy = default) => new(
        req.EmployeeId,
        req.ShiftId,
        req.WorkDate,
        approvedBy,
        string.IsNullOrWhiteSpace(req.Note) ? null : req.Note.Trim());
}
