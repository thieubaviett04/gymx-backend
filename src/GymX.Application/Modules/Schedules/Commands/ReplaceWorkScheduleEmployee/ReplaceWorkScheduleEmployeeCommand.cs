using GymX.Application.Modules.Schedules.DTOs.Request;
using GymX.Domain.Common.Models;
using MediatR;

namespace GymX.Application.Modules.Schedules.Commands.ReplaceWorkScheduleEmployee;

public record ReplaceWorkScheduleEmployeeCommand(
    Guid ScheduleId,
    Guid NewEmployeeId,
    Guid ApprovedBy,
    string? Note = null) : IRequest<Result<Guid>>
{
    public static ReplaceWorkScheduleEmployeeCommand FromRequest(
        Guid scheduleId,
        Guid approvedBy,
        ReplaceScheduleEmployeeRequest request) => new(
        scheduleId,
        request.NewEmployeeId,
        approvedBy,
        string.IsNullOrWhiteSpace(request.Note) ? null : request.Note.Trim());
}
