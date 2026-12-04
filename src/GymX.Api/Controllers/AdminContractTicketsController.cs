using GymX.Application.Modules.Members.Commands.ContractTickets;
using GymX.Application.Modules.Members.Queries.ContractTickets;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GymX.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/v1/admin")]
public class AdminContractTicketsController(IMediator mediator) : ControllerBase
{
    [HttpGet("package-renewals")]
    public async Task<IActionResult> GetRenewalTickets(
        [FromQuery] string? search,
        [FromQuery] string? status,
        [FromQuery] DateOnly? fromDate,
        [FromQuery] DateOnly? toDate,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
        => Ok(await mediator.Send(new GetRenewalTicketsQuery(search, status, fromDate, toDate, page, pageSize), cancellationToken));

    [HttpGet("package-renewals/{ticketId:guid}")]
    public async Task<IActionResult> GetRenewalTicketDetail(Guid ticketId, CancellationToken cancellationToken)
    {
        var result = await mediator.Send(new GetRenewalTicketDetailQuery(ticketId), cancellationToken);
        return result is null ? NotFound() : Ok(result);
    }

    [HttpPut("package-renewals/{ticketId:guid}")]
    public async Task<IActionResult> UpdateRenewalTicket(Guid ticketId, [FromBody] UpdateRenewalTicketRequest request, CancellationToken cancellationToken)
    {
        var result = await mediator.Send(new UpdateRenewalTicketCommand(
            ticketId, request.AddedMonths, request.AddedDays, request.AddedSessions, request.ExtensionDate, request.NewEndDate, request.Note), cancellationToken);
        return result.IsSuccess ? Ok(result.Value) : BadRequest(result.Error);
    }

    [HttpPatch("package-renewals/{ticketId:guid}/cancel")]
    public async Task<IActionResult> CancelRenewalTicket(Guid ticketId, [FromBody] TicketReasonRequest? request, CancellationToken cancellationToken)
    {
        var result = await mediator.Send(new CancelRenewalTicketCommand(ticketId, request?.Reason), cancellationToken);
        return result.IsSuccess ? Ok(result.Value) : BadRequest(result.Error);
    }

    [HttpPost("package-renewals/{ticketId:guid}/pay")]
    public async Task<IActionResult> PayRenewalTicket(Guid ticketId, [FromBody] PayContractTicketRequest? request, CancellationToken cancellationToken)
    {
        var result = await mediator.Send(new PayContractTicketCommand(
            ContractTicketTypes.Renewal,
            ticketId,
            request?.PaymentMethod ?? "VIETQR",
            request?.PaidAmount), cancellationToken);
        return result.IsSuccess ? Ok(result.Value) : BadRequest(result.Error);
    }

    [HttpGet("package-freezes")]
    public async Task<IActionResult> GetFreezeTickets(
        [FromQuery] string? search,
        [FromQuery] string? status,
        [FromQuery] DateOnly? fromDate,
        [FromQuery] DateOnly? toDate,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
        => Ok(await mediator.Send(new GetFreezeTicketsQuery(search, status, fromDate, toDate, page, pageSize), cancellationToken));

    [HttpGet("package-freezes/{ticketId:guid}")]
    public async Task<IActionResult> GetFreezeTicketDetail(Guid ticketId, CancellationToken cancellationToken)
    {
        var result = await mediator.Send(new GetFreezeTicketDetailQuery(ticketId), cancellationToken);
        return result is null ? NotFound() : Ok(result);
    }

    [HttpPut("package-freezes/{ticketId:guid}")]
    public async Task<IActionResult> UpdateFreezeTicket(Guid ticketId, [FromBody] UpdateFreezeTicketRequest request, CancellationToken cancellationToken)
    {
        var result = await mediator.Send(new UpdateFreezeTicketCommand(
            ticketId, request.FreezeStartDate, request.ResumeDate, request.FreezeMonths, request.FreezeDays, request.Reason, request.Note), cancellationToken);
        return result.IsSuccess ? Ok(result.Value) : BadRequest(result.Error);
    }

    [HttpPatch("package-freezes/{ticketId:guid}/cancel")]
    public async Task<IActionResult> CancelFreezeTicket(Guid ticketId, [FromBody] TicketReasonRequest? request, CancellationToken cancellationToken)
    {
        var result = await mediator.Send(new CancelFreezeTicketCommand(ticketId, request?.Reason), cancellationToken);
        return result.IsSuccess ? Ok(result.Value) : BadRequest(result.Error);
    }

    [HttpPost("package-freezes/{ticketId:guid}/pay")]
    public async Task<IActionResult> PayFreezeTicket(Guid ticketId, [FromBody] PayContractTicketRequest? request, CancellationToken cancellationToken)
    {
        var result = await mediator.Send(new PayContractTicketCommand(
            ContractTicketTypes.Freeze,
            ticketId,
            request?.PaymentMethod ?? "VIETQR",
            request?.PaidAmount), cancellationToken);
        return result.IsSuccess ? Ok(result.Value) : BadRequest(result.Error);
    }

    [HttpDelete("package-freezes/{ticketId:guid}")]
    public async Task<IActionResult> DeleteFreezeTicket(Guid ticketId, CancellationToken cancellationToken)
    {
        var result = await mediator.Send(new DeleteFreezeTicketCommand(ticketId), cancellationToken);
        return result.IsSuccess ? Ok(result.Value) : BadRequest(result.Error);
    }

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
        => Ok(await mediator.Send(new GetTransferTicketsQuery(search, status, fromDate, toDate, page, pageSize, memberPackageId), cancellationToken));

    [HttpGet("package-transfers/{ticketId:guid}")]
    public async Task<IActionResult> GetTransferTicketDetail(Guid ticketId, CancellationToken cancellationToken)
    {
        var result = await mediator.Send(new GetTransferTicketDetailQuery(ticketId), cancellationToken);
        return result is null ? NotFound() : Ok(result);
    }

    [HttpPut("package-transfers/{ticketId:guid}")]
    public async Task<IActionResult> UpdateTransferTicket(Guid ticketId, [FromBody] UpdateTransferTicketRequest request, CancellationToken cancellationToken)
    {
        var result = await mediator.Send(new UpdateTransferTicketCommand(ticketId, request.FeePayer), cancellationToken);
        return result.IsSuccess ? Ok(result.Value) : BadRequest(result.Error);
    }

    [HttpPatch("package-transfers/{ticketId:guid}/cancel")]
    public async Task<IActionResult> CancelTransferTicket(Guid ticketId, [FromBody] TicketReasonRequest? request, CancellationToken cancellationToken)
    {
        var result = await mediator.Send(new CancelTransferTicketCommand(ticketId, request?.Reason), cancellationToken);
        return result.IsSuccess ? Ok(result.Value) : BadRequest(result.Error);
    }

    [HttpPost("package-transfers/{ticketId:guid}/pay")]
    public async Task<IActionResult> PayTransferTicket(Guid ticketId, [FromBody] PayContractTicketRequest? request, CancellationToken cancellationToken)
    {
        var result = await mediator.Send(new PayContractTicketCommand(
            ContractTicketTypes.Transfer,
            ticketId,
            request?.PaymentMethod ?? "VIETQR",
            request?.PaidAmount), cancellationToken);
        return result.IsSuccess ? Ok(result.Value) : BadRequest(result.Error);
    }

    [HttpGet("package-cancellations")]
    public async Task<IActionResult> GetCancellationTickets(
        [FromQuery] string? search,
        [FromQuery] string? status,
        [FromQuery] DateOnly? fromDate,
        [FromQuery] DateOnly? toDate,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
        => Ok(await mediator.Send(new GetCancellationTicketsQuery(search, status, fromDate, toDate, page, pageSize), cancellationToken));

    [HttpGet("package-cancellations/{ticketId:guid}")]
    public async Task<IActionResult> GetCancellationTicketDetail(Guid ticketId, CancellationToken cancellationToken)
    {
        var result = await mediator.Send(new GetCancellationTicketDetailQuery(ticketId), cancellationToken);
        return result is null ? NotFound() : Ok(result);
    }

    [HttpPut("package-cancellations/{ticketId:guid}")]
    public async Task<IActionResult> UpdateCancellationTicket(Guid ticketId, [FromBody] UpdateCancellationTicketRequest request, CancellationToken cancellationToken)
    {
        var result = await mediator.Send(new UpdateCancellationTicketCommand(
            ticketId, request.CancelFee, request.RefundAmount, request.RefundDate, request.Reason, request.Note), cancellationToken);
        return result.IsSuccess ? Ok(result.Value) : BadRequest(result.Error);
    }

    [HttpPatch("package-cancellations/{ticketId:guid}/revoke")]
    public async Task<IActionResult> RevokeCancellationTicket(Guid ticketId, [FromBody] TicketReasonRequest? request, CancellationToken cancellationToken)
    {
        var result = await mediator.Send(new RevokeCancellationTicketCommand(ticketId, request?.Reason), cancellationToken);
        return result.IsSuccess ? Ok(result.Value) : BadRequest(result.Error);
    }

    [HttpDelete("package-cancellations/{ticketId:guid}")]
    public async Task<IActionResult> DeleteCancellationTicket(Guid ticketId, CancellationToken cancellationToken)
    {
        var result = await mediator.Send(new DeleteCancellationTicketCommand(ticketId), cancellationToken);
        return result.IsSuccess ? Ok(result.Value) : BadRequest(result.Error);
    }

    [HttpGet("members/{id:guid}/packages/{packageId:guid}/transfer-preview")]
    public async Task<IActionResult> GetTransferPreview(Guid id, Guid packageId, [FromQuery] Guid? targetMemberId, [FromQuery] Guid? trainerId, CancellationToken cancellationToken)
        => Ok(await mediator.Send(new GetTransferPreviewQuery(id, packageId, targetMemberId, trainerId), cancellationToken));

    [HttpGet("members/{id:guid}/packages/{packageId:guid}/cancel-preview")]
    public async Task<IActionResult> GetCancelPreview(Guid id, Guid packageId, CancellationToken cancellationToken)
        => Ok(await mediator.Send(new GetCancelPreviewQuery(id, packageId), cancellationToken));

    [HttpPost("members/{id:guid}/packages/{packageId:guid}/cancellations")]
    public async Task<IActionResult> CreateCancellationTicket(Guid id, Guid packageId, [FromBody] CreateCancellationTicketRequest request, CancellationToken cancellationToken)
    {
        var result = await mediator.Send(new CreateCancellationTicketCommand(
            id, packageId, request.CancelDate, request.CancelFee, request.RefundAmount, request.RefundDate, request.RefundPaymentMethod, request.TicketCode, request.Reason, request.Note), cancellationToken);
        return result.IsSuccess ? Ok(result.Value) : BadRequest(result.Error);
    }

    [HttpPost("members/{id:guid}/packages/{packageId:guid}/pay")]
    public async Task<IActionResult> PayMemberPackage(Guid id, Guid packageId, [FromBody] PayMemberPackageRequest request, CancellationToken cancellationToken)
    {
        var result = await mediator.Send(new PayMemberPackageCommand(id, packageId, request.Amount, request.PaymentMethod ?? "CASH", request.Note), cancellationToken);
        return result.IsSuccess ? Ok(result.Value) : BadRequest(result.Error);
    }
}

public record TicketReasonRequest(string? Reason);
public record UpdateRenewalTicketRequest(int AddedMonths, int AddedDays, int AddedSessions, DateOnly ExtensionDate, DateOnly NewEndDate, string? Note);
public record UpdateFreezeTicketRequest(DateOnly FreezeStartDate, DateOnly ResumeDate, int FreezeMonths, int FreezeDays, string? Reason, string? Note);
public record UpdateTransferTicketRequest(string? FeePayer);
public record UpdateCancellationTicketRequest(decimal CancelFee, decimal RefundAmount, DateOnly? RefundDate, string? Reason, string? Note);
public record CreateCancellationTicketRequest(DateOnly? CancelDate, decimal CancelFee, decimal RefundAmount, DateOnly? RefundDate, string? RefundPaymentMethod, string? TicketCode, string? Reason, string? Note);
public record PayMemberPackageRequest(decimal Amount, string? PaymentMethod, string? Note);
public record PayContractTicketRequest(string? PaymentMethod, decimal? PaidAmount);
