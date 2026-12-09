using GymX.Api.Common.Controllers;
using GymX.Application.Modules.Violations.Queries.GetMyViolationById;
using GymX.Application.Modules.Violations.Queries.GetMyViolations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GymX.Api.Controllers.PayrollController;

[Route("api/v1/staff/violations")]
[Authorize]
public class StaffViolationsController : ApiControllerBase
{
    [HttpGet("my-violations")]
    public async Task<IActionResult> GetMyViolations(
        [FromQuery] string? search,
        [FromQuery] string? status,
        [FromQuery] DateTime? fromDate,
        [FromQuery] DateTime? toDate,
        [FromQuery] string? sortBy,
        [FromQuery] int pageIndex = 1,
        [FromQuery] int pageSize = 10,
        CancellationToken cancellationToken = default)
        => HandleResult(await Sender.Send(
            new GetMyViolationsQuery(search, status, fromDate, toDate, sortBy, pageIndex, pageSize),
            cancellationToken));

    [HttpGet("my-violations/{id:guid}")]
    public async Task<IActionResult> GetMyViolationById(
        [FromRoute] Guid id,
        CancellationToken cancellationToken = default)
        => HandleResult(await Sender.Send(new GetMyViolationByIdQuery(id), cancellationToken));
}
