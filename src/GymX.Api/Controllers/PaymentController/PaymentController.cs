using System.Text.Json;
using GymX.Api.Common.Controllers;
using GymX.Application.Modules.Payments.Commands.CancelPayment;
using GymX.Application.Modules.Payments.Commands.CreateInvoice;
using GymX.Application.Modules.Payments.Commands.ProcessWebhookPayload;
using GymX.Application.Modules.Payments.Queries.GetPaymentStatus;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GymX.Api.Controllers.PaymentController;

[Route("api/v1/payments")]
public class PaymentController(ISender sender) : ApiControllerBase
{

    [HttpPost]
    public async Task<IActionResult> CreatePayment(
        [FromBody] CreatePaymentApiRequest request,
        CancellationToken cancellationToken = default)
    {
        var command = new CreateInvoiceCommand(
            MemberId: request.MemberId,
            Amount: request.Amount,
            Description: request.Description ?? "Thanh toan GymX",
            BuyerName: request.BuyerName,
            BuyerEmail: request.BuyerEmail,
            BuyerPhone: request.BuyerPhone);

        var result = await sender.Send(command, cancellationToken);
        if (!result.IsSuccess)
        {
            return BadRequest(new { success = false, error = result.Error });
        }

        return Ok(new { success = true, data = result.Value });
    }

    [HttpGet("{orderCode:long}/status")]
    public async Task<IActionResult> GetPaymentStatus(
        [FromRoute] long orderCode,
        CancellationToken cancellationToken = default)
    {
        var result = await sender.Send(new GetPaymentStatusQuery(orderCode), cancellationToken);
        if (result.IsSuccess)
        {
            return Ok(new { success = true, data = result.Value });
        }

        return result.Error.Code switch
        {
            "Invoice.NotFound" => NotFound(new { success = false, error = result.Error }),
            _ => BadRequest(new { success = false, error = result.Error })
        };
    }

    [HttpPost("{orderCode:long}/cancel")]
    public async Task<IActionResult> CancelPayment(
        [FromRoute] long orderCode,
        CancellationToken cancellationToken = default)
    {
        var result = await sender.Send(new CancelPaymentCommand(orderCode), cancellationToken);
        if (result.IsSuccess)
        {
            return Ok(new { success = true, message = "Đã huỷ giao dịch thanh toán." });
        }

        return result.Error.Code switch
        {
            "Invoice.NotFound" => NotFound(new { success = false, error = result.Error }),
            _ => BadRequest(new { success = false, error = result.Error })
        };
    }

    [AllowAnonymous]
    [HttpPost("webhook")]
    public async Task<IActionResult> HandleWebhook(
        [FromBody] JsonElement webhookBody,
        CancellationToken cancellationToken = default)
    {
        var rawPayload = webhookBody.GetRawText();
        var result = await sender.Send(new ProcessPaymentWebhookCommand(rawPayload), cancellationToken);

        if (!result.IsSuccess)
        {
            return BadRequest(new { success = false, message = result.Error.Description });
        }

        return Ok(new { success = true });
    }
}

public record CreatePaymentApiRequest(
    Guid? MemberId,
    decimal Amount,
    string? Description,
    string? BuyerName,
    string? BuyerEmail,
    string? BuyerPhone);
