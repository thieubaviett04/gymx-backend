using GymX.Api.Common.Controllers;
using GymX.Application.Modules.Schedules.Commands.CancelMyWorkSchedule;
using GymX.Application.Modules.Schedules.Commands.RegisterMyWorkSchedules;
using GymX.Application.Modules.Schedules.DTOs.Request;
using GymX.Application.Modules.Schedules.Queries.GetMyWeeklySchedule;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GymX.Api.Controllers.SchedulesController;

[Route("api/v1/staff/schedules")]
[Authorize]
public class StaffSchedulesController : ApiControllerBase
{
    [HttpGet("my-weekly")]
    public async Task<IActionResult> GetMyWeeklySchedule(
        [FromQuery] string? weekStart,
        [FromQuery] bool includeCancelled = false,
        [FromQuery] bool allStaff = false,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(weekStart) || !DateOnly.TryParse(weekStart, out var parsedDate))
        {
            var today = DateOnly.FromDateTime(DateTime.UtcNow.AddHours(7));
            var diff = (7 + (today.DayOfWeek - DayOfWeek.Monday)) % 7;
            parsedDate = today.AddDays(-diff);
        }

        return HandleResult(await Sender.Send(new GetMyWeeklyScheduleQuery(parsedDate, includeCancelled, allStaff), cancellationToken));
    }

    [HttpPost("register")]
    public async Task<IActionResult> RegisterMySchedules(
        [FromBody] RegisterMySchedulesRequest request,
        CancellationToken cancellationToken = default)
        => HandleResult(
            await Sender.Send(new RegisterMyWorkSchedulesCommand(request.Items ?? []), cancellationToken),
            "Gửi đăng ký ca làm việc thành công.");

    [HttpPatch("{id:guid}/cancel")]
    public async Task<IActionResult> CancelMySchedule(
        [FromRoute] Guid id,
        CancellationToken cancellationToken = default)
        => HandleResult(
            await Sender.Send(new CancelMyWorkScheduleCommand(id), cancellationToken),
            "Hủy đăng ký ca làm việc thành công.");
}
