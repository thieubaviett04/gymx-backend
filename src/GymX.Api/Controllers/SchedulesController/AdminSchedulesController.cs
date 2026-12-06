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
        [FromQuery] bool includeCancelled = false,
        CancellationToken cancellationToken = default)
    {
        DateOnly parsedDate;
        if (string.IsNullOrWhiteSpace(weekStart) || !DateOnly.TryParse(weekStart, out parsedDate))
        {
            var today = DateOnly.FromDateTime(DateTime.UtcNow.AddHours(7));
            var diff = (7 + (today.DayOfWeek - DayOfWeek.Monday)) % 7;
            parsedDate = today.AddDays(-diff);
        }

        var result = await sender.Send(new GetWeeklyScheduleQuery(parsedDate, includeCancelled), cancellationToken);

        if (result.IsSuccess)
        {
            return Ok(new { success = true, data = result.Value });
        }

        return BadRequest(new { error = result.Error });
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
    {
        var result = await sender.Send(
            new GetScheduleRegistrationsQuery(search, status, position, fromDate, toDate, page, pageSize),
            cancellationToken);

        if (result.IsSuccess)
        {
            return Ok(new { success = true, data = result.Value });
        }

        return BadRequest(new { error = result.Error });
    }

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
    {
        var result = await sender.Send(
            new GetWeeklyScheduleRegistrationsQuery(search, status, position, fromDate, toDate, page, pageSize),
            cancellationToken);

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
            "Shift.Inactive" => Conflict(new { error = result.Error }),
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
            "Schedule.AlreadyRejected" => Conflict(new { error = result.Error }),
            "Schedule.InvalidState" => Conflict(new { error = result.Error }),
            "Schedule.HasAttendance" => Conflict(new { error = result.Error }),
            "Schedule.PastDate" => Conflict(new { error = result.Error }),
            _ => BadRequest(new { error = result.Error })
        };
    }

    [HttpPatch("{id:guid}/cancel")]
    public async Task<IActionResult> CancelSchedule(
        [FromRoute] Guid id,
        CancellationToken cancellationToken = default)
    {
        var result = await sender.Send(new CancelWorkScheduleCommand(id), cancellationToken);

        if (result.IsSuccess)
        {
            return Ok(new { success = true, data = result.Value, message = "Hủy ca làm việc thành công." });
        }

        return result.Error.Code switch
        {
            "Schedule.NotFound" => NotFound(new { error = result.Error }),
            "Schedule.AlreadyCancelled" => Conflict(new { error = result.Error }),
            "Schedule.InvalidState" => Conflict(new { error = result.Error }),
            "Schedule.HasAttendance" => Conflict(new { error = result.Error }),
            "Schedule.PastDate" => Conflict(new { error = result.Error }),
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
        var approverId = GetCurrentUserId();
        var result = await sender.Send(AssignWorkScheduleCommand.FromRequest(request, approverId), cancellationToken);

        if (result.IsSuccess)
        {
            return Ok(new { success = true, data = new { id = result.Value }, message = "Phân công ca làm việc thành công." });
        }

        return result.Error.Code switch
        {
            "Employee.NotFound" => NotFound(new { error = result.Error }),
            "Shift.NotFound" => NotFound(new { error = result.Error }),
            "Employee.Inactive" => Conflict(new { error = result.Error }),
            "Schedule.PastDate" => Conflict(new { error = result.Error }),
            "Schedule.DuplicateEntry" => Conflict(new { error = result.Error }),
            "Schedule.ShiftFull" => Conflict(new { error = result.Error }),
            _ => BadRequest(new { error = result.Error })
        };
    }

    [HttpPut("{id:guid}/replace")]
    public async Task<IActionResult> ReplaceScheduleEmployee(
        [FromRoute] Guid id,
        [FromBody] ReplaceScheduleEmployeeRequest request,
        CancellationToken cancellationToken = default)
    {
        var approverId = GetCurrentUserId();
        var result = await sender.Send(
            ReplaceWorkScheduleEmployeeCommand.FromRequest(id, approverId, request),
            cancellationToken);

        if (result.IsSuccess)
        {
            return Ok(new { success = true, data = new { id = result.Value }, message = "Đổi nhân sự ca làm việc thành công." });
        }

        return result.Error.Code switch
        {
            "Schedule.NotFound" => NotFound(new { error = result.Error }),
            "Employee.NotFound" => NotFound(new { error = result.Error }),
            "Schedule.InvalidState" => Conflict(new { error = result.Error }),
            "Schedule.HasAttendance" => Conflict(new { error = result.Error }),
            "Schedule.PastDate" => Conflict(new { error = result.Error }),
            "Schedule.SameEmployee" => Conflict(new { error = result.Error }),
            "Employee.Inactive" => Conflict(new { error = result.Error }),
            "Shift.Inactive" => Conflict(new { error = result.Error }),
            "Schedule.DuplicateEntry" => Conflict(new { error = result.Error }),
            "Schedule.ShiftFull" => Conflict(new { error = result.Error }),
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
            return Ok(new { success = true, message = "Xóa ca làm việc thành công." });
        }

        return result.Error.Code switch
        {
            "Schedule.NotFound" => NotFound(new { error = result.Error }),
            "Schedule.InvalidState" => Conflict(new { error = result.Error }),
            "Schedule.HasAttendance" => Conflict(new { error = result.Error }),
            _ => BadRequest(new { error = result.Error })
        };
    }
}
