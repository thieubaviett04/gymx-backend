using GymX.Api.Common.Controllers;
using GymX.Application.Modules.Contracts.Commands.PayContractTicket;
using GymX.Application.Modules.Contracts.DTOs.Request;
using GymX.Application.Modules.ContractTransfers.Commands.CancelTransferTicket;
using GymX.Application.Modules.ContractTransfers.Commands.TransferMemberPackage;
using GymX.Application.Modules.ContractTransfers.Commands.UpdateTransferTicket;
using GymX.Application.Modules.ContractTransfers.DTOs.Request;
using GymX.Application.Modules.ContractTransfers.Queries.GetTransferPreview;
using GymX.Application.Modules.ContractTransfers.Queries.GetTransferTicketDetail;
using GymX.Application.Modules.ContractTransfers.Queries.GetTransferTickets;
using GymX.Domain.Constants;
using GymX.Domain.Constants.Contracts;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GymX.Api.Controllers.ContractsController;

[Route("api/v1/admin")]
[Authorize(Roles = $"{RoleCode.Admin},{RoleCode.Receptionist}")]
public class ContractTransfersController : ApiControllerBase
{
    [HttpGet("members/{id:guid}/packages/{packageId:guid}/transfer-preview")]
    public async Task<IActionResult> GetTransferPreview(
        [FromRoute] Guid id,
        [FromRoute] Guid packageId,
        [FromQuery] Guid? targetMemberId,
        [FromQuery] Guid? trainerId,
        CancellationToken cancellationToken = default)
        => HandleResult(await Sender.Send(
            new GetTransferPreviewQuery(id, packageId, targetMemberId, trainerId),
            cancellationToken));

    [HttpPost("members/{id:guid}/packages/{packageId:guid}/transfer")]
    public async Task<IActionResult> TransferPackage(
        [FromRoute] Guid id,
        [FromRoute] Guid packageId,
        [FromBody] TransferPackageRequest request,
        CancellationToken cancellationToken = default)
        => HandleResult(await Sender.Send(
            TransferMemberPackageCommand.FromRequest(id, packageId, request),
            cancellationToken));

    [HttpGet("package-transfers")]
    public async Task<IActionResult> GetTransferTickets(
        [FromQuery] string? search,
        [FromQuery] string? status,
        [FromQuery] DateOnly? fromDate,
        [FromQuery] DateOnly? toDate,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] Guid? memberPackageId = null,
        CancellationToken cancellationToken = default)
        => HandleResult(await Sender.Send(
            new GetTransferTicketsQuery(search, status, fromDate, toDate, page, pageSize, memberPackageId),
            cancellationToken));

    [HttpGet("package-transfers/{ticketId:guid}")]
    public async Task<IActionResult> GetTransferTicketDetail(
        [FromRoute] Guid ticketId,
        CancellationToken cancellationToken = default)
        => HandleResult(await Sender.Send(new GetTransferTicketDetailQuery(ticketId), cancellationToken));

    [HttpPut("package-transfers/{ticketId:guid}")]
    public async Task<IActionResult> UpdateTransferTicket(
        [FromRoute] Guid ticketId,
        [FromBody] UpdateTransferTicketRequest request,
        CancellationToken cancellationToken = default)
        => HandleResult(await Sender.Send(
            new UpdateTransferTicketCommand(ticketId, request.FeePayer),
            cancellationToken));

    [HttpPatch("package-transfers/{ticketId:guid}/cancel")]
    public async Task<IActionResult> CancelTransferTicket(
        [FromRoute] Guid ticketId,
        [FromBody] TicketReasonRequest? request,
        CancellationToken cancellationToken = default)
        => HandleResult(await Sender.Send(
            new CancelTransferTicketCommand(ticketId, request?.Reason),
            cancellationToken));

    [HttpPost("package-transfers/{ticketId:guid}/pay")]
    public async Task<IActionResult> PayTransferTicket(
        [FromRoute] Guid ticketId,
        [FromBody] PayContractTicketRequest? request,
        CancellationToken cancellationToken = default)
        => HandleResult(await Sender.Send(
            new PayContractTicketCommand(
                ContractTicketTypes.Transfer,
                ticketId,
                request?.PaymentMethod ?? "VIETQR",
                request?.PaidAmount),
            cancellationToken));
}
