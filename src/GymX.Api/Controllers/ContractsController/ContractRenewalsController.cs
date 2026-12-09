using GymX.Api.Common.Controllers;
using GymX.Application.Modules.Contracts.Commands.PayContractTicket;
using GymX.Application.Modules.Contracts.DTOs.Request;
using GymX.Application.Modules.ContractRenewals.Commands.CancelRenewalTicket;
using GymX.Application.Modules.ContractRenewals.Commands.RenewMemberPackage;
using GymX.Application.Modules.ContractRenewals.Commands.UpdateRenewalTicket;
using GymX.Application.Modules.ContractRenewals.DTOs.Request;
using GymX.Application.Modules.ContractRenewals.Queries.GetRenewalTicketDetail;
using GymX.Application.Modules.ContractRenewals.Queries.GetRenewalTickets;
using GymX.Domain.Constants;
using GymX.Domain.Constants.Contracts;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GymX.Api.Controllers.ContractsController;

[Route("api/v1/admin")]
[Authorize(Roles = $"{RoleCode.Admin},{RoleCode.Receptionist}")]
public class ContractRenewalsController : ApiControllerBase
{
    [HttpPost("members/{id:guid}/packages/renew")]
    public async Task<IActionResult> RenewPackage(
        [FromRoute] Guid id,
        [FromBody] RenewPackageRequest request,
        CancellationToken cancellationToken = default)
        => HandleResult(await Sender.Send(RenewMemberPackageCommand.FromRequest(id, request), cancellationToken));

    [HttpGet("package-renewals")]
    public async Task<IActionResult> GetRenewalTickets(
        [FromQuery] string? search,
        [FromQuery] string? status,
        [FromQuery] DateOnly? fromDate,
        [FromQuery] DateOnly? toDate,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
        => HandleResult(await Sender.Send(
            new GetRenewalTicketsQuery(search, status, fromDate, toDate, page, pageSize),
            cancellationToken));

    [HttpGet("package-renewals/{ticketId:guid}")]
    public async Task<IActionResult> GetRenewalTicketDetail(
        [FromRoute] Guid ticketId,
        CancellationToken cancellationToken = default)
        => HandleResult(await Sender.Send(new GetRenewalTicketDetailQuery(ticketId), cancellationToken));

    [HttpPut("package-renewals/{ticketId:guid}")]
    public async Task<IActionResult> UpdateRenewalTicket(
        [FromRoute] Guid ticketId,
        [FromBody] UpdateRenewalTicketRequest request,
        CancellationToken cancellationToken = default)
        => HandleResult(await Sender.Send(
            new UpdateRenewalTicketCommand(
                ticketId,
                request.AddedMonths,
                request.AddedDays,
                request.AddedSessions,
                request.ExtensionDate,
                request.NewEndDate,
                request.Note),
            cancellationToken));

    [HttpPatch("package-renewals/{ticketId:guid}/cancel")]
    public async Task<IActionResult> CancelRenewalTicket(
        [FromRoute] Guid ticketId,
        [FromBody] TicketReasonRequest? request,
        CancellationToken cancellationToken = default)
        => HandleResult(await Sender.Send(new CancelRenewalTicketCommand(ticketId, request?.Reason), cancellationToken));

    [HttpPost("package-renewals/{ticketId:guid}/pay")]
    public async Task<IActionResult> PayRenewalTicket(
        [FromRoute] Guid ticketId,
        [FromBody] PayContractTicketRequest? request,
        CancellationToken cancellationToken = default)
        => HandleResult(await Sender.Send(
            new PayContractTicketCommand(
                ContractTicketTypes.Renewal,
                ticketId,
                request?.PaymentMethod ?? "VIETQR",
                request?.PaidAmount),
            cancellationToken));
}
