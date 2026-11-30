using GymX.Application.Modules.Schedules.DTOs.Request;
using GymX.Domain.Common.Models;
using MediatR;

namespace GymX.Application.Modules.Schedules.Commands.AssignWorkSchedule;

public record AssignWorkScheduleCommand(
    Guid EmployeeId,
    Guid ShiftId,
    DateOnly WorkDate,
    string? Note = null) : IRequest<Result<Guid>>
{
    public static AssignWorkScheduleCommand FromRequest(AssignScheduleRequest req) => new(
        req.EmployeeId,
        req.ShiftId,
        req.WorkDate,
        string.IsNullOrWhiteSpace(req.Note) ? null : req.Note.Trim());
}
