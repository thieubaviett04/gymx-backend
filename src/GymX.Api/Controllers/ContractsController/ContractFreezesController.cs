using GymX.Api.Common.Controllers;
using GymX.Application.Modules.Contracts.Commands.PayContractTicket;
using GymX.Application.Modules.Contracts.DTOs.Request;
using GymX.Application.Modules.ContractFreezes.Commands.CancelFreezeTicket;
using GymX.Application.Modules.ContractFreezes.Commands.DeleteFreezeTicket;
using GymX.Application.Modules.ContractFreezes.Commands.ReinstateMemberPackage;
using GymX.Application.Modules.ContractFreezes.Commands.SuspendMemberPackage;
using GymX.Application.Modules.ContractFreezes.Commands.UpdateFreezeTicket;
using GymX.Application.Modules.ContractFreezes.DTOs.Request;
using GymX.Application.Modules.ContractFreezes.Queries.GetFreezeTicketDetail;
using GymX.Application.Modules.ContractFreezes.Queries.GetFreezeTickets;
using GymX.Domain.Constants;
using GymX.Domain.Constants.Contracts;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GymX.Api.Controllers.ContractsController;

[Route("api/v1/admin")]
[Authorize(Roles = $"{RoleCode.Admin},{RoleCode.Receptionist}")]
public class ContractFreezesController : ApiControllerBase
{
    [HttpPatch("members/{id:guid}/packages/{packageId:guid}/suspend")]
    public async Task<IActionResult> SuspendPackage(
        [FromRoute] Guid id,
        [FromRoute] Guid packageId,
        [FromBody] FreezePackageRequest request,
        CancellationToken cancellationToken = default)
        => HandleResult(await Sender.Send(SuspendMemberPackageCommand.FromRequest(id, packageId, request), cancellationToken));

    [HttpPatch("members/{id:guid}/packages/{packageId:guid}/reinstate")]
    public async Task<IActionResult> ReinstatePackage(
        [FromRoute] Guid id,
        [FromRoute] Guid packageId,
        [FromBody] ReinstatePackageRequest? request = null,
        CancellationToken cancellationToken = default)
        => HandleResult(await Sender.Send(new ReinstateMemberPackageCommand(id, packageId, request?.ResumeDate), cancellationToken));

    [HttpGet("package-freezes")]
    public async Task<IActionResult> GetFreezeTickets(
        [FromQuery] string? search,
        [FromQuery] string? status,
        [FromQuery] DateOnly? fromDate,
        [FromQuery] DateOnly? toDate,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
        => HandleResult(await Sender.Send(
            new GetFreezeTicketsQuery(search, status, fromDate, toDate, page, pageSize),
            cancellationToken));

    [HttpGet("package-freezes/{ticketId:guid}")]
    public async Task<IActionResult> GetFreezeTicketDetail(
        [FromRoute] Guid ticketId,
        CancellationToken cancellationToken = default)
        => HandleResult(await Sender.Send(new GetFreezeTicketDetailQuery(ticketId), cancellationToken));

    [HttpPut("package-freezes/{ticketId:guid}")]
    public async Task<IActionResult> UpdateFreezeTicket(
        [FromRoute] Guid ticketId,
        [FromBody] UpdateFreezeTicketRequest request,
        CancellationToken cancellationToken = default)
        => HandleResult(await Sender.Send(
            new UpdateFreezeTicketCommand(
                ticketId,
                request.FreezeStartDate,
                request.ResumeDate,
                request.FreezeMonths,
                request.FreezeDays,
                request.Reason,
                request.Note),
            cancellationToken));

    [HttpPatch("package-freezes/{ticketId:guid}/cancel")]
    public async Task<IActionResult> CancelFreezeTicket(
        [FromRoute] Guid ticketId,
        [FromBody] TicketReasonRequest? request,
        CancellationToken cancellationToken = default)
        => HandleResult(await Sender.Send(new CancelFreezeTicketCommand(ticketId, request?.Reason), cancellationToken));

    [HttpPost("package-freezes/{ticketId:guid}/pay")]
    public async Task<IActionResult> PayFreezeTicket(
        [FromRoute] Guid ticketId,
        [FromBody] PayContractTicketRequest? request,
        CancellationToken cancellationToken = default)
        => HandleResult(await Sender.Send(
            new PayContractTicketCommand(
                ContractTicketTypes.Freeze,
                ticketId,
                request?.PaymentMethod ?? "VIETQR",
                request?.PaidAmount),
            cancellationToken));

    [HttpDelete("package-freezes/{ticketId:guid}")]
    public async Task<IActionResult> DeleteFreezeTicket(
        [FromRoute] Guid ticketId,
        CancellationToken cancellationToken = default)
        => HandleResult(await Sender.Send(new DeleteFreezeTicketCommand(ticketId), cancellationToken));
}
