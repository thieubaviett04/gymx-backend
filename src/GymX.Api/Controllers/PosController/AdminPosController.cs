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
using GymX.Domain.Constants.Identity;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GymX.Api.Controllers.PosController;

[ApiController]
[Route("api/v1/admin/pos")]
[Authorize(Roles = $"{RoleCode.Admin},{RoleCode.Receptionist}")]
public class AdminPosController(ISender sender) : ControllerBase
{
    [HttpPost("checkout")]
    public async Task<IActionResult> Checkout(
        [FromBody] PosCheckoutRequest request,
        CancellationToken cancellationToken = default)
    {
        var result = await sender.Send(new CheckoutPosCommand(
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
            request.Note), cancellationToken);

        if (result.IsSuccess)
        {
            return Ok(new { success = true, data = result.Value });
        }

        return result.Error.Code switch
        {
            "Auth.Unauthorized" => Unauthorized(new { error = result.Error }),
            "Member.NotFound" => NotFound(new { error = result.Error }),
            _ => BadRequest(new { error = result.Error })
        };
    }

    [HttpGet("catalog")]
    public async Task<IActionResult> GetCatalog(CancellationToken cancellationToken = default)
    {
        var result = await sender.Send(new GetPosCatalogQuery(), cancellationToken);
        if (result.IsSuccess)
        {
            return Ok(new { success = true, data = result.Value });
        }

        return BadRequest(new { error = result.Error });
    }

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
    {
        var result = await sender.Send(
            new GetDayTicketsQuery(date, fromDate, toDate, search, status, customerType, page, pageSize),
            cancellationToken);

        if (result.IsSuccess)
        {
            return Ok(new { success = true, data = result.Value });
        }

        return BadRequest(new { error = result.Error });
    }

    [HttpGet("tickets/{id:guid}")]
    public async Task<IActionResult> GetTicketDetail(
        [FromRoute] Guid id,
        CancellationToken cancellationToken = default)
    {
        var result = await sender.Send(new GetDayTicketDetailQuery(id), cancellationToken);
        if (result.IsSuccess)
        {
            return Ok(new { success = true, data = result.Value });
        }

        return result.Error.Code == "DayTicket.NotFound"
            ? NotFound(new { error = result.Error })
            : BadRequest(new { error = result.Error });
    }

    [HttpPatch("tickets/{id:guid}/use")]
    public async Task<IActionResult> MarkTicketUsed(
        [FromRoute] Guid id,
        CancellationToken cancellationToken = default)
    {
        var result = await sender.Send(new MarkDayTicketUsedCommand(id), cancellationToken);
        if (result.IsSuccess)
        {
            return Ok(new { success = true, data = result.Value });
        }

        return result.Error.Code switch
        {
            "DayTicket.NotFound" => NotFound(new { error = result.Error }),
            "DayTicket.AlreadyUsed" => Conflict(new { error = result.Error }),
            _ => BadRequest(new { error = result.Error })
        };
    }

    [HttpPatch("tickets/{id:guid}/cancel")]
    public async Task<IActionResult> CancelTicket(
        [FromRoute] Guid id,
        [FromBody] CancelDayTicketRequest? request,
        CancellationToken cancellationToken = default)
    {
        var result = await sender.Send(new CancelDayTicketCommand(id, request?.Reason), cancellationToken);
        if (result.IsSuccess)
        {
            return Ok(new { success = true, data = result.Value });
        }

        return result.Error.Code switch
        {
            "DayTicket.NotFound" => NotFound(new { error = result.Error }),
            "DayTicket.AlreadyUsed" or "DayTicket.AlreadyCancelled" => Conflict(new { error = result.Error }),
            _ => BadRequest(new { error = result.Error })
        };
    }

    [HttpPost("tickets/{id:guid}/pay")]
    public async Task<IActionResult> PayTicket(
        [FromRoute] Guid id,
        [FromBody] PayDayTicketRequest? request,
        CancellationToken cancellationToken = default)
    {
        var result = await sender.Send(
            new PayDayTicketCommand(id, request?.PaymentMethod ?? "VIETQR"),
            cancellationToken);

        if (result.IsSuccess)
        {
            return Ok(new { success = true, data = result.Value });
        }

        return result.Error.Code switch
        {
            "DayTicket.NotFound" => NotFound(new { error = result.Error }),
            "DayTicket.NotPendingPayment" or "Invoice.AlreadyProcessed" => Conflict(new { error = result.Error }),
            _ => BadRequest(new { error = result.Error })
        };
    }

    [HttpDelete("tickets/{id:guid}")]
    public async Task<IActionResult> DeleteTicket(
        [FromRoute] Guid id,
        CancellationToken cancellationToken = default)
    {
        var result = await sender.Send(new DeleteDayTicketCommand(id), cancellationToken);
        if (result.IsSuccess)
        {
            return Ok(new { success = true, data = result.Value });
        }

        return result.Error.Code switch
        {
            "DayTicket.NotFound" => NotFound(new { error = result.Error }),
            "DayTicket.CannotDelete" => Conflict(new { error = result.Error }),
            _ => BadRequest(new { error = result.Error })
        };
    }
}
