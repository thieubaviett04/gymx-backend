using GymX.Api.Common.Controllers;
using GymX.Application.Modules.POS.Commands.CancelDayTicket;
using GymX.Application.Modules.POS.Commands.CheckoutPos;
using GymX.Application.Modules.POS.Commands.DeleteDayTicket;
using GymX.Application.Modules.POS.Commands.MarkDayTicketUsed;
using GymX.Application.Modules.POS.Commands.PayDayTicket;
using GymX.Application.Modules.POS.DTOs;
using GymX.Application.Modules.POS.Queries.GetDayTicketDetail;
using GymX.Application.Modules.POS.Queries.GetDayTickets;
using GymX.Application.Modules.POS.Queries.GetPosCatalog;
using GymX.Domain.Constants;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GymX.Api.Controllers.PosController;

[Route("api/v1/admin/pos")]
[Authorize(Roles = $"{RoleCode.Admin},{RoleCode.Receptionist}")]
public class AdminPosController : ApiControllerBase
{
    [HttpPost("checkout")]
    public async Task<IActionResult> Checkout(
        [FromBody] PosCheckoutRequest request,
        CancellationToken cancellationToken = default)
        => HandleResult(await Sender.Send(new CheckoutPosCommand(
            request.Items,
            request.CustomerType,
            request.MemberId,
            request.GuestName,
            request.GuestPhone,
            request.TicketTypeCode,
            request.TicketDate,
            request.Quantity,
            request.IsGrouped,
            request.ApplyVat,
            request.VatPercent,
            request.PriceIncludesVat,
            request.PaymentMethod,
            request.Note,
            request.SalesEmployeeId), cancellationToken));

    [HttpGet("catalog")]
    public async Task<IActionResult> GetCatalog(CancellationToken cancellationToken = default)
        => HandleResult(await Sender.Send(new GetPosCatalogQuery(), cancellationToken));

    [HttpGet("tickets")]
    public async Task<IActionResult> GetTickets(
        [FromQuery] DateOnly? date,
        [FromQuery] DateOnly? fromDate,
        [FromQuery] DateOnly? toDate,
        [FromQuery] string? search,
        [FromQuery] string? status,
        [FromQuery] string? customerType,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
        => HandleResult(await Sender.Send(
            new GetDayTicketsQuery(date, fromDate, toDate, search, status, customerType, page, pageSize),
            cancellationToken));

    [HttpGet("tickets/{id:guid}")]
    public async Task<IActionResult> GetTicketDetail(
        [FromRoute] Guid id,
        CancellationToken cancellationToken = default)
        => HandleResult(await Sender.Send(new GetDayTicketDetailQuery(id), cancellationToken));

    [HttpPatch("tickets/{id:guid}/use")]
    public async Task<IActionResult> MarkTicketUsed(
        [FromRoute] Guid id,
        CancellationToken cancellationToken = default)
        => HandleResult(await Sender.Send(new MarkDayTicketUsedCommand(id), cancellationToken));

    [HttpPatch("tickets/{id:guid}/cancel")]
    public async Task<IActionResult> CancelTicket(
        [FromRoute] Guid id,
        [FromBody] CancelDayTicketRequest? request,
        CancellationToken cancellationToken = default)
        => HandleResult(await Sender.Send(new CancelDayTicketCommand(id, request?.Reason), cancellationToken));

    [HttpPost("tickets/{id:guid}/pay")]
    public async Task<IActionResult> PayTicket(
        [FromRoute] Guid id,
        [FromBody] PayDayTicketRequest? request,
        CancellationToken cancellationToken = default)
        => HandleResult(await Sender.Send(
            new PayDayTicketCommand(id, request?.PaymentMethod ?? PaymentMethodType.VietQr),
            cancellationToken));

    [HttpDelete("tickets/{id:guid}")]
    public async Task<IActionResult> DeleteTicket(
        [FromRoute] Guid id,
        CancellationToken cancellationToken = default)
        => HandleResult(await Sender.Send(new DeleteDayTicketCommand(id), cancellationToken));
}
