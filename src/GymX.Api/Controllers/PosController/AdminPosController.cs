using GymX.Application.Modules.POS.Commands.CheckoutPos;
using GymX.Application.Modules.POS.Commands.MarkDayTicketUsed;
using GymX.Application.Modules.POS.DTOs;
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
            request.PaymentMethod,
            request.Note), cancellationToken);

        if (result.IsSuccess)
        {
            return Ok(new { success = true, data = result.Value });
        }

        return result.Error.Code switch
        {
            "Auth.Unauthorized" => Unauthorized(new { error = result.Error }),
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
        [FromQuery] string? search,
        [FromQuery] string? status,
        CancellationToken cancellationToken = default)
    {
        var result = await sender.Send(new GetDayTicketsQuery(date, search, status), cancellationToken);
        if (result.IsSuccess)
        {
            return Ok(new { success = true, data = result.Value });
        }

        return BadRequest(new { error = result.Error });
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
}
