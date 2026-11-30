using GymX.Application.Common.Interfaces;
using GymX.Application.Modules.Schedules.Commands.ApproveWorkSchedule;
using GymX.Application.Modules.Schedules.Commands.AssignWorkSchedule;
using GymX.Application.Modules.Schedules.Commands.BulkApproveWorkSchedules;
using GymX.Application.Modules.Schedules.Commands.DeleteWorkSchedule;
using GymX.Application.Modules.Schedules.Commands.RejectWorkSchedule;
using GymX.Application.Modules.Schedules.DTOs.Request;
using GymX.Application.Modules.Schedules.Queries.GetWeeklySchedule;
using GymX.Domain.Constants.Identity;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GymX.Api.Controllers.SchedulesController;

[ApiController]
[Route("api/v1/admin/schedules")]
[Authorize(Policy = PolicyNames.RequireAdmin)]
public class AdminSchedulesController(
    ISender sender,
    ICurrentUserService currentUserService) : ControllerBase
{
    private Guid GetCurrentUserId()
    {
        return Guid.TryParse(currentUserService.UserId, out var id) ? id : Guid.Empty;
    }

    [HttpGet("weekly")]
    public async Task<IActionResult> GetWeeklySchedule(
        [FromQuery] string? weekStart,
        CancellationToken cancellationToken = default)
    {
        DateOnly parsedDate;
        if (string.IsNullOrWhiteSpace(weekStart) || !DateOnly.TryParse(weekStart, out parsedDate))
        {
            var today = DateOnly.FromDateTime(DateTime.UtcNow);
            var diff = (7 + (today.DayOfWeek - DayOfWeek.Monday)) % 7;
            parsedDate = today.AddDays(-diff);
        }

        var result = await sender.Send(new GetWeeklyScheduleQuery(parsedDate), cancellationToken);

        if (result.IsSuccess)
        {
            return Ok(new { success = true, data = result.Value });
        }

        return BadRequest(new { error = result.Error });
    }

    [HttpPatch("{id:guid}/approve")]
    public async Task<IActionResult> ApproveSchedule(
        [FromRoute] Guid id,
        CancellationToken cancellationToken = default)
    {
        var approverId = GetCurrentUserId();
        var result = await sender.Send(new ApproveWorkScheduleCommand(id, approverId), cancellationToken);

        if (result.IsSuccess)
        {
            return Ok(new { success = true, data = result.Value, message = "Duyệt ca làm việc thành công." });
        }

        return result.Error.Code switch
        {
            "Schedule.NotFound" => NotFound(new { error = result.Error }),
            "Schedule.NotPending" => Conflict(new { error = result.Error }),
            "Schedule.ShiftFull" => Conflict(new { error = result.Error }),
            _ => BadRequest(new { error = result.Error })
        };
    }

    [HttpPatch("{id:guid}/reject")]
    public async Task<IActionResult> RejectSchedule(
        [FromRoute] Guid id,
        [FromBody] RejectScheduleRequest request,
        CancellationToken cancellationToken = default)
    {
        var rejecterId = GetCurrentUserId();
        var result = await sender.Send(RejectWorkScheduleCommand.FromRequest(id, rejecterId, request), cancellationToken);

        if (result.IsSuccess)
        {
            return Ok(new { success = true, data = result.Value, message = "Từ chối ca làm việc thành công." });
        }

        return result.Error.Code switch
        {
            "Schedule.NotFound" => NotFound(new { error = result.Error }),
            _ => BadRequest(new { error = result.Error })
        };
    }

    [HttpPost("bulk-approve")]
    public async Task<IActionResult> BulkApproveSchedules(
        [FromBody] BulkApproveSchedulesRequest request,
        CancellationToken cancellationToken = default)
    {
        var approverId = GetCurrentUserId();
        var result = await sender.Send(new BulkApproveWorkSchedulesCommand(request.Ids, approverId), cancellationToken);

        if (result.IsSuccess)
        {
            return Ok(new { success = true, data = result.Value, message = "Xử lý duyệt hàng loạt thành công." });
        }

        return BadRequest(new { error = result.Error });
    }

    [HttpPost("assign")]
    public async Task<IActionResult> AssignSchedule(
        [FromBody] AssignScheduleRequest request,
        CancellationToken cancellationToken = default)
    {
        var result = await sender.Send(AssignWorkScheduleCommand.FromRequest(request), cancellationToken);

        if (result.IsSuccess)
        {
            return Ok(new { success = true, data = new { id = result.Value }, message = "Phân công ca làm việc thành công." });
        }

        return result.Error.Code switch
        {
            "Employee.NotFound" => NotFound(new { error = result.Error }),
            "Shift.NotFound" => NotFound(new { error = result.Error }),
            "Schedule.DuplicateEntry" => Conflict(new { error = result.Error }),
            _ => BadRequest(new { error = result.Error })
        };
    }

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> DeleteSchedule(
        [FromRoute] Guid id,
        CancellationToken cancellationToken = default)
    {
        var result = await sender.Send(new DeleteWorkScheduleCommand(id), cancellationToken);

        if (result.IsSuccess)
        {
            return Ok(new { success = true, message = "Hủy ca làm việc thành công." });
        }

        return result.Error.Code switch
        {
            "Schedule.NotFound" => NotFound(new { error = result.Error }),
            _ => BadRequest(new { error = result.Error })
        };
    }
}
