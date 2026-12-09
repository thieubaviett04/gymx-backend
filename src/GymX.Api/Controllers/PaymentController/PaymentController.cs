using System.Text.Json;
using GymX.Api.Common.Controllers;
using GymX.Application.Modules.Payments.Commands.CancelPayment;
using GymX.Application.Modules.Payments.Commands.CreateInvoice;
using GymX.Application.Modules.Payments.Commands.ProcessWebhookPayload;
using GymX.Application.Modules.Payments.Queries.GetPaymentStatus;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GymX.Api.Controllers.PaymentController;

[Route("api/v1/payments")]
public class PaymentController : ApiControllerBase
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

        return HandleResult(await Sender.Send(command, cancellationToken));
    }

    [HttpGet("{orderCode:long}/status")]
    public async Task<IActionResult> GetPaymentStatus(
        [FromRoute] long orderCode,
        CancellationToken cancellationToken = default)
        => HandleResult(await Sender.Send(new GetPaymentStatusQuery(orderCode), cancellationToken));

    [HttpPost("{orderCode:long}/cancel")]
    public async Task<IActionResult> CancelPayment(
        [FromRoute] long orderCode,
        CancellationToken cancellationToken = default)
        => HandleResult(
            await Sender.Send(new CancelPaymentCommand(orderCode), cancellationToken),
            "Đã huỷ giao dịch thanh toán.");

    [AllowAnonymous]
    [HttpPost("webhook")]
    public async Task<IActionResult> HandleWebhook(
        [FromBody] JsonElement webhookBody,
        CancellationToken cancellationToken = default)
    {
        var rawPayload = webhookBody.GetRawText();
        var result = await Sender.Send(new ProcessPaymentWebhookCommand(rawPayload), cancellationToken);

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
    string? BuyerName = null,
    string? BuyerEmail = null,
    string? BuyerPhone = null);
