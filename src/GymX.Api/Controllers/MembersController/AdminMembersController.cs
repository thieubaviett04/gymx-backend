using GymX.Api.Common.Controllers;
using GymX.Application.Modules.Members.Commands.ChangeMemberStatus;
using GymX.Application.Modules.Members.Commands.CreateMember;
using GymX.Application.Modules.Members.Commands.DeleteMember;
using GymX.Application.Modules.Members.Commands.UpdateMember;
using GymX.Application.Modules.Members.DTOs.Request;
using GymX.Application.Modules.Members.Queries.GetMemberCheckins;
using GymX.Application.Modules.Members.Queries.GetMemberDetail;
using GymX.Application.Modules.Members.Queries.GetMembersPaged;
using GymX.Application.Modules.Members.Queries.GetMemberTransactions;
using GymX.Domain.Constants;
using GymX.Domain.Constants.Identity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GymX.Api.Controllers.MembersController;

[Route("api/v1/admin/members")]
[Authorize(Roles = $"{RoleCode.Admin},{RoleCode.Receptionist}")]
public class AdminMembersController : ApiControllerBase
{
    [HttpGet]
    public async Task<IActionResult> GetMembers(
        [FromQuery] string? search,
        [FromQuery] string? status,
        [FromQuery] int? page,
        [FromQuery] int pageIndex = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] string? customerSource = null,
        [FromQuery] string? attendanceLevel = null,
        [FromQuery] string? debtStatus = null,
        CancellationToken cancellationToken = default)
        => HandleResult(await Sender.Send(
            new GetMembersPagedQuery(search, status, page ?? pageIndex, pageSize, customerSource, attendanceLevel, debtStatus),
            cancellationToken));

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetMemberById(
        [FromRoute] Guid id,
        CancellationToken cancellationToken = default)
        => HandleResult(await Sender.Send(new GetMemberDetailQuery(id), cancellationToken));

    [HttpPatch("{id:guid}/status")]
    public async Task<IActionResult> ChangeMemberStatus(
        [FromRoute] Guid id,
        [FromBody] ChangeStatusBody request,
        CancellationToken cancellationToken = default)
    {
        DateOnly? effectiveDate = null;
        if (!string.IsNullOrWhiteSpace(request.EffectiveDate))
        {
            if (!DateOnly.TryParse(request.EffectiveDate.Trim(), out var parsedDate))
            {
                return BadRequest(new
                {
                    success = false,
                    error = new
                    {
                        code = "Member.InvalidUnlockDate",
                        description = "Định dạng ngày mở khóa không hợp lệ."
                    }
                });
            }

            effectiveDate = parsedDate;
        }

        return HandleResult(await Sender.Send(
            new ChangeMemberStatusCommand(id, request.Status, effectiveDate),
            cancellationToken));
    }

    [HttpPost]
    public async Task<IActionResult> CreateMember(
        [FromBody] CreateMemberRequest request,
        CancellationToken cancellationToken = default)
    {
        var result = await Sender.Send(CreateMemberCommand.FromRequest(request), cancellationToken);
        return HandleCreatedResult(nameof(GetMemberById), new { id = result.IsSuccess ? result.Value.Id : Guid.Empty }, result);
    }

    [HttpPatch("{id:guid}")]
    public async Task<IActionResult> UpdateMember(
        [FromRoute] Guid id,
        [FromBody] UpdateMemberProfileRequest request,
        CancellationToken cancellationToken = default)
        => HandleResult(await Sender.Send(UpdateMemberCommand.FromRequest(id, request), cancellationToken));

    [HttpDelete("{id:guid}")]
    [Authorize(Policy = PolicyNames.RequireAdmin)]
    public async Task<IActionResult> DeleteMember(
        [FromRoute] Guid id,
        CancellationToken cancellationToken = default)
        => HandleResult(await Sender.Send(new DeleteMemberCommand(id), cancellationToken));

    [HttpGet("{id:guid}/checkin-history")]
    public async Task<IActionResult> GetCheckinHistory(
        [FromRoute] Guid id,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
        => HandleResult(await Sender.Send(new GetMemberCheckinsQuery(id, page, pageSize), cancellationToken));

    [HttpGet("{id:guid}/transactions")]
    public async Task<IActionResult> GetTransactions(
        [FromRoute] Guid id,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
        => HandleResult(await Sender.Send(new GetMemberTransactionsQuery(id, page, pageSize), cancellationToken));
}

public sealed record ChangeStatusBody(string Status, string? EffectiveDate = null);
