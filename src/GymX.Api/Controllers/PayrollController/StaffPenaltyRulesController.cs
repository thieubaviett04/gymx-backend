using GymX.Api.Common.Controllers;
using GymX.Application.Modules.PenaltyRules.Queries.GetPenaltyRuleById;
using GymX.Application.Modules.PenaltyRules.Queries.GetPenaltyRules;
using GymX.Application.Modules.PenaltyRules.Queries.GetPenaltyRuleViolators;
using GymX.Domain.Constants;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GymX.Api.Controllers.PayrollController;

[Route("api/v1/staff/penalty-rules")]
[Authorize]
public class StaffPenaltyRulesController : ApiControllerBase
{
    [HttpGet]
    public async Task<IActionResult> GetActivePenaltyRules(
        [FromQuery] string? search,
        [FromQuery] string? severity,
        [FromQuery] string? targetAudience,
        [FromQuery] string? sortBy,
        [FromQuery] int pageIndex = 1,
        [FromQuery] int pageSize = 10,
        CancellationToken cancellationToken = default)
        => HandleResult(await Sender.Send(
            new GetPenaltyRulesQuery(search, severity, "ACTIVE", targetAudience, sortBy, pageIndex, pageSize),
            cancellationToken));

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetPenaltyRuleById(
        [FromRoute] Guid id,
        CancellationToken cancellationToken = default)
        => HandleResult(await Sender.Send(new GetPenaltyRuleByIdQuery(id), cancellationToken));

    [HttpGet("{id:guid}/violators")]
    [Authorize(Roles = $"{RoleCode.Admin},{RoleCode.Receptionist}")]
    public async Task<IActionResult> GetPenaltyRuleViolators(
        [FromRoute] Guid id,
        [FromQuery] int pageIndex = 1,
        [FromQuery] int pageSize = 10,
        CancellationToken cancellationToken = default)
        => HandleResult(await Sender.Send(new GetPenaltyRuleViolatorsQuery(id, pageIndex, pageSize), cancellationToken));
}
