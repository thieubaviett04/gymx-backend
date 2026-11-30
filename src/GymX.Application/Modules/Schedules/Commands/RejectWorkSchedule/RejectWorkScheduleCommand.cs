using GymX.Application.Modules.Schedules.DTOs.Request;
using GymX.Application.Modules.Schedules.DTOs.Response;
using GymX.Domain.Common.Models;
using MediatR;

namespace GymX.Application.Modules.Schedules.Commands.RejectWorkSchedule;

public record RejectWorkScheduleCommand(
    Guid ScheduleId,
    Guid RejectedBy,
    string Reason) : IRequest<Result<WorkScheduleStatusDto>>
{
    public static RejectWorkScheduleCommand FromRequest(Guid scheduleId, Guid rejectedBy, RejectScheduleRequest req) => new(
        scheduleId,
        rejectedBy,
        req.Reason.Trim());
}
