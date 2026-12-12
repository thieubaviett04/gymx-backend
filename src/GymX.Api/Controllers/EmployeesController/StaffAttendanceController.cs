using GymX.Api.Common.Controllers;
using GymX.Application.Modules.Employees.Queries.GetMyCheckinById;
using GymX.Application.Modules.Employees.Queries.GetMyCheckins;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GymX.Api.Controllers.EmployeesController;

[Route("api/v1/staff/attendance")]
[Authorize]
public class StaffAttendanceController : ApiControllerBase
{
    [HttpGet("my-checkins")]
    public async Task<IActionResult> GetMyCheckins(
        [FromQuery] int pageIndex = 1,
        [FromQuery] int pageSize = 10,
        [FromQuery] DateOnly? fromDate = null,
        [FromQuery] DateOnly? toDate = null,
        [FromQuery] string? status = null,
        [FromQuery] string? search = null,
        CancellationToken cancellationToken = default)
        => HandleResult(await Sender.Send(
            new GetMyCheckinsQuery(pageIndex, pageSize, fromDate, toDate, status, search),
            cancellationToken));

    [HttpGet("my-checkins/{attendanceId:guid}")]
    public async Task<IActionResult> GetMyCheckinById(
        [FromRoute] Guid attendanceId,
        CancellationToken cancellationToken = default)
        => HandleResult(await Sender.Send(new GetMyCheckinByIdQuery(attendanceId), cancellationToken));
}
