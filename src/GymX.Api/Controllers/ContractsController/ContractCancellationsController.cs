using GymX.Api.Common.Controllers;
using GymX.Application.Modules.ContractCancellations.Commands.CancelMemberPackage;
using GymX.Application.Modules.ContractCancellations.Commands.CreateCancellationTicket;
using GymX.Application.Modules.ContractCancellations.Commands.DeleteCancellationTicket;
using GymX.Application.Modules.ContractCancellations.Commands.PayCancellationTicket;
using GymX.Application.Modules.ContractCancellations.Commands.RevokeCancellationTicket;
using GymX.Application.Modules.ContractCancellations.Commands.UpdateCancellationTicket;
using GymX.Application.Modules.ContractCancellations.DTOs.Request;
using GymX.Application.Modules.ContractCancellations.Queries.GetCancellationTicketDetail;
using GymX.Application.Modules.ContractCancellations.Queries.GetCancellationTickets;
using GymX.Application.Modules.ContractCancellations.Queries.GetCancelPreview;
using GymX.Application.Modules.Contracts.DTOs.Request;
using GymX.Domain.Constants;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GymX.Api.Controllers.ContractsController;

[Route("api/v1/admin")]
[Authorize(Roles = $"{RoleCode.Admin},{RoleCode.Receptionist}")]
public class ContractCancellationsController : ApiControllerBase
{
    [HttpGet("members/{id:guid}/packages/{packageId:guid}/cancel-preview")]
    public async Task<IActionResult> GetCancelPreview(
        [FromRoute] Guid id,
        [FromRoute] Guid packageId,
        CancellationToken cancellationToken = default)
        => HandleResult(await Sender.Send(new GetCancelPreviewQuery(id, packageId), cancellationToken));

    [HttpPatch("members/{id:guid}/packages/{packageId:guid}/cancel")]
    public async Task<IActionResult> CancelPackage(
        [FromRoute] Guid id,
        [FromRoute] Guid packageId,
        [FromBody] CancelPackageRequest? request,
        CancellationToken cancellationToken = default)
        => HandleResult(await Sender.Send(new CancelMemberPackageCommand(id, packageId, request?.Reason), cancellationToken));

    [HttpPost("members/{id:guid}/packages/{packageId:guid}/cancellations")]
    public async Task<IActionResult> CreateCancellationTicket(
        [FromRoute] Guid id,
        [FromRoute] Guid packageId,
        [FromBody] CreateCancellationTicketRequest request,
        CancellationToken cancellationToken = default)
        => HandleResult(await Sender.Send(
            new CreateCancellationTicketCommand(
                id,
                packageId,
                request.CancelDate,
                request.CancelFee,
                request.RefundAmount,
                request.RefundDate,
                request.RefundPaymentMethod,
                request.TicketCode,
                request.Reason,
                request.Note,
                request.SalesEmployeeId,
                request.PaymentMethod,
                request.PaidAmount),
            cancellationToken));

    [HttpGet("package-cancellations")]
    public async Task<IActionResult> GetCancellationTickets(
        [FromQuery] string? search,
        [FromQuery] string? status,
        [FromQuery] DateOnly? fromDate,
        [FromQuery] DateOnly? toDate,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
        => HandleResult(await Sender.Send(
            new GetCancellationTicketsQuery(search, status, fromDate, toDate, page, pageSize),
            cancellationToken));

    [HttpGet("package-cancellations/{ticketId:guid}")]
    public async Task<IActionResult> GetCancellationTicketDetail(
        [FromRoute] Guid ticketId,
        CancellationToken cancellationToken = default)
        => HandleResult(await Sender.Send(new GetCancellationTicketDetailQuery(ticketId), cancellationToken));

    [HttpPut("package-cancellations/{ticketId:guid}")]
    public async Task<IActionResult> UpdateCancellationTicket(
        [FromRoute] Guid ticketId,
        [FromBody] UpdateCancellationTicketRequest request,
        CancellationToken cancellationToken = default)
        => HandleResult(await Sender.Send(
            new UpdateCancellationTicketCommand(
                ticketId,
                request.CancelFee,
                request.RefundAmount,
                request.RefundDate,
                request.Reason,
                request.Note),
            cancellationToken));

    [HttpPatch("package-cancellations/{ticketId:guid}/revoke")]
    public async Task<IActionResult> RevokeCancellationTicket(
        [FromRoute] Guid ticketId,
        [FromBody] TicketReasonRequest? request,
        CancellationToken cancellationToken = default)
        => HandleResult(await Sender.Send(new RevokeCancellationTicketCommand(ticketId, request?.Reason), cancellationToken));

    [HttpPost("package-cancellations/{ticketId:guid}/pay")]
    public async Task<IActionResult> PayCancellationTicket(
        [FromRoute] Guid ticketId,
        [FromBody] PayContractTicketRequest? request,
        CancellationToken cancellationToken = default)
        => HandleResult(await Sender.Send(
            new PayCancellationTicketCommand(
                ticketId,
                request?.PaymentMethod ?? PaymentMethodType.Cash,
                request?.PaidAmount),
            cancellationToken));

    [HttpDelete("package-cancellations/{ticketId:guid}")]
    public async Task<IActionResult> DeleteCancellationTicket(
        [FromRoute] Guid ticketId,
        CancellationToken cancellationToken = default)
        => HandleResult(await Sender.Send(new DeleteCancellationTicketCommand(ticketId), cancellationToken));
}
