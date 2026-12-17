using System.Security.Claims;
using GymX.Api.Common.Controllers;
using GymX.Application.Modules.ConsultationRequests.Commands.CreateConsultationRequest;
using GymX.Application.Modules.ConsultationRequests.Commands.DeleteConsultationRequest;
using GymX.Application.Modules.ConsultationRequests.Commands.UpdateConsultationStatus;
using GymX.Application.Modules.ConsultationRequests.DTOs.Request;
using GymX.Application.Modules.ConsultationRequests.Queries.GetConsultationRequestById;
using GymX.Application.Modules.ConsultationRequests.Queries.GetConsultationRequests;
using GymX.Domain.Constants;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GymX.Api.Controllers.MembersController;

public class ConsultationsController : ApiControllerBase
{
    [HttpPost("/api/v1/public/consultations")]
    [AllowAnonymous]
    public async Task<IActionResult> CreatePublicConsultation(
        [FromBody] CreateConsultationRequestPayload payload,
        CancellationToken cancellationToken = default)
    {
        var result = await Sender.Send(
            CreateConsultationRequestCommand.FromPayload(payload),
            cancellationToken);

        return HandleCreatedResult(
            nameof(GetConsultationById),
            new { id = result.IsSuccess ? result.Value.Id : Guid.Empty },
            result);
    }

    [HttpGet("/api/v1/admin/consultations")]
    [Authorize(Roles = $"{RoleCode.Admin},{RoleCode.Receptionist}")]
    public async Task<IActionResult> GetConsultations(
        [FromQuery] string? search,
        [FromQuery] string? status,
        [FromQuery] int pageIndex = 1,
        [FromQuery] int pageSize = 10,
        CancellationToken cancellationToken = default)
        => HandleResult(await Sender.Send(
            new GetConsultationRequestsQuery(search, status, pageIndex, pageSize),
            cancellationToken));

    [HttpGet("/api/v1/admin/consultations/{id:guid}")]
    [Authorize(Roles = $"{RoleCode.Admin},{RoleCode.Receptionist}")]
    public async Task<IActionResult> GetConsultationById(
        [FromRoute] Guid id,
        CancellationToken cancellationToken = default)
        => HandleResult(await Sender.Send(new GetConsultationRequestByIdQuery(id), cancellationToken));

    [HttpPatch("/api/v1/admin/consultations/{id:guid}/status")]
    [Authorize(Roles = $"{RoleCode.Admin},{RoleCode.Receptionist}")]
    public async Task<IActionResult> UpdateConsultationStatus(
        [FromRoute] Guid id,
        [FromBody] UpdateConsultationStatusPayload payload,
        CancellationToken cancellationToken = default)
    {
        var userIdStr = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!Guid.TryParse(userIdStr, out var actorUserId))
        {
            return Unauthorized();
        }

        return HandleResult(await Sender.Send(
            new UpdateConsultationStatusCommand(id, payload.Status, payload.StaffNote, actorUserId),
            cancellationToken));
    }

    [HttpDelete("/api/v1/admin/consultations/{id:guid}")]
    [Authorize(Roles = $"{RoleCode.Admin},{RoleCode.Receptionist}")]
    public async Task<IActionResult> DeleteConsultation(
        [FromRoute] Guid id,
        CancellationToken cancellationToken = default)
        => HandleResult(await Sender.Send(new DeleteConsultationRequestCommand(id), cancellationToken));
}
