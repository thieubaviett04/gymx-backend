using GymX.Api.Common.Controllers;
using GymX.Application.Common.Interfaces;
using GymX.Application.Modules.Schedules.Commands.ApproveWorkSchedule;
using GymX.Application.Modules.Schedules.Commands.AssignWorkSchedule;
using GymX.Application.Modules.Schedules.Commands.BulkApproveWorkSchedules;
using GymX.Application.Modules.Schedules.Commands.CancelWorkSchedule;
using GymX.Application.Modules.Schedules.Commands.DeleteWorkSchedule;
using GymX.Application.Modules.Schedules.Commands.RejectWorkSchedule;
using GymX.Application.Modules.Schedules.Commands.ReplaceWorkScheduleEmployee;
using GymX.Application.Modules.Schedules.DTOs.Request;
using GymX.Application.Modules.Schedules.Queries.GetScheduleRegistrations;
using GymX.Application.Modules.Schedules.Queries.GetWeeklySchedule;
using GymX.Application.Modules.Schedules.Queries.GetWeeklyScheduleRegistrations;
using GymX.Domain.Constants.Identity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GymX.Api.Controllers.SchedulesController;

[Route("api/v1/admin/schedules")]
[Authorize(Policy = PolicyNames.RequireAdmin)]
public class AdminSchedulesController(ICurrentUserService currentUserService) : ApiControllerBase
{
    private Guid GetCurrentUserId()
        => Guid.TryParse(currentUserService.UserId, out var id) ? id : Guid.Empty;

    [HttpGet("weekly")]
    public async Task<IActionResult> GetWeeklySchedule(
        [FromQuery] string? weekStart,
        [FromQuery] bool includeCancelled = false,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(weekStart) || !DateOnly.TryParse(weekStart, out var parsedDate))
        {
            var today = DateOnly.FromDateTime(DateTime.UtcNow.AddHours(7));
            var diff = (7 + (today.DayOfWeek - DayOfWeek.Monday)) % 7;
            parsedDate = today.AddDays(-diff);
        }

        return HandleResult(await Sender.Send(new GetWeeklyScheduleQuery(parsedDate, includeCancelled), cancellationToken));
    }

    [HttpGet("registrations")]
    public async Task<IActionResult> GetScheduleRegistrations(
        [FromQuery] string? search,
        [FromQuery] string? status,
        [FromQuery] string? position,
        [FromQuery] DateOnly? fromDate,
        [FromQuery] DateOnly? toDate,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 10,
        CancellationToken cancellationToken = default)
        => HandleResult(await Sender.Send(
            new GetScheduleRegistrationsQuery(search, status, position, fromDate, toDate, page, pageSize),
            cancellationToken));

    [HttpGet("weekly-registrations")]
    public async Task<IActionResult> GetWeeklyScheduleRegistrations(
        [FromQuery] string? search,
        [FromQuery] string? status,
        [FromQuery] string? position,
        [FromQuery] DateOnly? fromDate,
        [FromQuery] DateOnly? toDate,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 10,
        CancellationToken cancellationToken = default)
        => HandleResult(await Sender.Send(
            new GetWeeklyScheduleRegistrationsQuery(search, status, position, fromDate, toDate, page, pageSize),
            cancellationToken));

    [HttpPatch("{id:guid}/approve")]
    public async Task<IActionResult> ApproveSchedule(
        [FromRoute] Guid id,
        CancellationToken cancellationToken = default)
        => HandleResult(
            await Sender.Send(new ApproveWorkScheduleCommand(id, GetCurrentUserId()), cancellationToken),
            "Duyệt ca làm việc thành công.");

    [HttpPatch("{id:guid}/reject")]
    public async Task<IActionResult> RejectSchedule(
        [FromRoute] Guid id,
        [FromBody] RejectScheduleRequest request,
        CancellationToken cancellationToken = default)
        => HandleResult(
            await Sender.Send(RejectWorkScheduleCommand.FromRequest(id, GetCurrentUserId(), request), cancellationToken),
            "Từ chối ca làm việc thành công.");

    [HttpPatch("{id:guid}/cancel")]
    public async Task<IActionResult> CancelSchedule(
        [FromRoute] Guid id,
        CancellationToken cancellationToken = default)
        => HandleResult(
            await Sender.Send(new CancelWorkScheduleCommand(id), cancellationToken),
            "Hủy ca làm việc thành công.");

    [HttpPost("bulk-approve")]
    public async Task<IActionResult> BulkApproveSchedules(
        [FromBody] BulkApproveSchedulesRequest request,
        CancellationToken cancellationToken = default)
        => HandleResult(
            await Sender.Send(new BulkApproveWorkSchedulesCommand(request.Ids, GetCurrentUserId()), cancellationToken),
            "Xử lý duyệt hàng loạt thành công.");

    [HttpPost("assign")]
    public async Task<IActionResult> AssignSchedule(
        [FromBody] AssignScheduleRequest request,
        CancellationToken cancellationToken = default)
    {
        var result = await Sender.Send(AssignWorkScheduleCommand.FromRequest(request, GetCurrentUserId()), cancellationToken);
        return result.IsSuccess
            ? Ok(new { success = true, data = new { id = result.Value }, message = "Phân công ca làm việc thành công." })
            : HandleResult(result);
    }

    [HttpPut("{id:guid}/replace")]
    public async Task<IActionResult> ReplaceScheduleEmployee(
        [FromRoute] Guid id,
        [FromBody] ReplaceScheduleEmployeeRequest request,
        CancellationToken cancellationToken = default)
    {
        var result = await Sender.Send(
            ReplaceWorkScheduleEmployeeCommand.FromRequest(id, GetCurrentUserId(), request),
            cancellationToken);
        return result.IsSuccess
            ? Ok(new { success = true, data = new { id = result.Value }, message = "Đổi nhân sự ca làm việc thành công." })
            : HandleResult(result);
    }

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> DeleteSchedule(
        [FromRoute] Guid id,
        CancellationToken cancellationToken = default)
        => HandleResult(
            await Sender.Send(new DeleteWorkScheduleCommand(id), cancellationToken),
            "Xóa ca làm việc thành công.");
}
