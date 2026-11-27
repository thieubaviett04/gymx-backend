using System.Globalization;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using GymX.Api.Common.Controllers;
using GymX.Application.Modules.Payments.Commands.CancelPayment;
using GymX.Application.Modules.Payments.Commands.CreateInvoice;
using GymX.Application.Modules.Payments.Commands.HandleWebhook;
using GymX.Application.Modules.Payments.Commands.ProcessWebhookPayload;
using GymX.Application.Modules.Payments.Queries.GetPaymentStatus;
using GymX.Domain.Constants;
using GymX.Infrastructure.Options;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

namespace GymX.Api.Controllers.PaymentController;

[Route("api/v1/payments")]
public class PaymentController(
    ISender sender,
    IOptions<PayOSOptions> payOsOptions) : ApiControllerBase
{
    private readonly PayOSOptions _payOsOptions = payOsOptions.Value;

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

    [AllowAnonymous]
    [HttpPost("sandbox/simulate")]
    public async Task<IActionResult> SimulateSandboxPayment(
        [FromBody] SimulateSandboxPaymentRequest request,
        CancellationToken cancellationToken = default)
    {
        if (!_payOsOptions.UseSandbox)
        {
            return NotFound(new { success = false, message = "Sandbox payment mode is disabled." });
        }

        var result = await sender.Send(
            new HandlePaymentWebhookCommand(request.OrderCode, request.Success),
            cancellationToken);

        if (!result.IsSuccess)
        {
            return result.Error.Code switch
            {
                "Invoice.NotFound" => NotFound(new { success = false, error = result.Error }),
                _ => BadRequest(new { success = false, error = result.Error })
            };
        }

        return Ok(new
        {
            success = true,
            message = request.Success
                ? "Giả lập thanh toán thành công. Đã cập nhật hoá đơn và phát sự kiện SignalR."
                : "Giả lập huỷ thanh toán thành công."
        });
    }

    [AllowAnonymous]
    [HttpGet("sandbox/checkout")]
    [Produces("text/html")]
    public async Task<IActionResult> GetSandboxCheckoutPage(
        [FromQuery] long orderCode,
        CancellationToken cancellationToken = default)
    {
        if (!_payOsOptions.UseSandbox)
        {
            return NotFound("Sandbox payment mode is disabled.");
        }

        var statusResult = await sender.Send(new GetPaymentStatusQuery(orderCode), cancellationToken);
        if (!statusResult.IsSuccess)
        {
            return NotFound($"Không tìm thấy giao dịch với OrderCode {orderCode}.");
        }

        var order = statusResult.Value;
        var encoder = HtmlEncoder.Default;
        var formattedAmount = order.Amount.ToString("N0", CultureInfo.GetCultureInfo("vi-VN"));
        var isPending = string.Equals(order.InvoiceStatus, InvoiceStatus.Pending, StringComparison.OrdinalIgnoreCase);

        var html = new StringBuilder()
            .AppendLine("<!DOCTYPE html>")
            .AppendLine("<html lang=\"vi\">")
            .AppendLine("<head>")
            .AppendLine("  <meta charset=\"utf-8\" />")
            .AppendLine("  <meta name=\"viewport\" content=\"width=device-width, initial-scale=1\" />")
            .AppendLine("  <title>GymX Sandbox Checkout</title>")
            .AppendLine("  <style>")
            .AppendLine("    body { font-family: system-ui, sans-serif; background: #f1f5f9; margin: 0; padding: 24px; display: flex; justify-content: center; align-items: center; min-height: 100vh; }")
            .AppendLine("    .card { background: #fff; border: 1px solid #e2e8f0; border-radius: 14px; padding: 28px; max-width: 440px; width: 100%; box-shadow: 0 8px 24px rgba(15,23,42,.08); }")
            .AppendLine("    .badge { display: inline-block; padding: 4px 10px; border-radius: 999px; font-size: 12px; font-weight: 600; background: #fef3c7; color: #92400e; }")
            .AppendLine("    .badge.paid { background: #dcfce7; color: #166534; }")
            .AppendLine("    .badge.cancelled { background: #fee2e2; color: #991b1b; }")
            .AppendLine("    h1 { font-size: 20px; margin: 12px 0 4px; color: #0f172a; }")
            .AppendLine("    .meta { margin: 18px 0; border-top: 1px solid #f1f5f9; border-bottom: 1px solid #f1f5f9; padding: 14px 0; font-size: 14px; color: #334155; }")
            .AppendLine("    .row { display: flex; justify-content: space-between; margin: 8px 0; gap: 12px; }")
            .AppendLine("    .amount { font-size: 24px; font-weight: 700; color: #064343; }")
            .AppendLine("    .actions { display: flex; gap: 10px; margin-top: 18px; }")
            .AppendLine("    button { flex: 1; height: 42px; border-radius: 8px; border: 0; font-weight: 600; cursor: pointer; font-size: 14px; }")
            .AppendLine("    .btn-pay { background: #064343; color: #fff; }")
            .AppendLine("    .btn-cancel { background: #fff; color: #dc2626; border: 1px solid #fecaca; }")
            .AppendLine("    .msg { margin-top: 14px; font-size: 13px; color: #0f172a; }")
            .AppendLine("  </style>")
            .AppendLine("</head>")
            .AppendLine("<body>")
            .AppendLine("  <div class=\"card\">")
            .AppendLine($"    <span class=\"badge {(order.InvoiceStatus == InvoiceStatus.Paid ? "paid" : order.InvoiceStatus == InvoiceStatus.Cancelled ? "cancelled" : "")}\">SANDBOX · {encoder.Encode(order.InvoiceStatus)}</span>")
            .AppendLine("    <h1>Cổng thanh toán giả lập GymX</h1>")
            .AppendLine("    <div class=\"meta\">")
            .AppendLine($"      <div class=\"row\"><span>OrderCode</span><strong>{order.OrderCode}</strong></div>")
            .AppendLine($"      <div class=\"row\"><span>Hóa đơn</span><strong>{encoder.Encode(order.InvoiceNumber)}</strong></div>")
            .AppendLine($"      <div class=\"row\"><span>Loại</span><strong>{encoder.Encode(order.ReferenceType)}</strong></div>")
            .AppendLine($"      <div class=\"row\"><span>Khách hàng</span><strong>{encoder.Encode(order.CustomerName ?? "Khách vãng lai")}</strong></div>")
            .AppendLine($"      <div class=\"row\"><span>Số tiền</span><span class=\"amount\">{encoder.Encode(formattedAmount)} ₫</span></div>")
            .AppendLine("    </div>")
            .AppendLine(isPending
                ? "    <div class=\"actions\"><button class=\"btn-pay\" onclick=\"simulate(true)\">Thanh toán thành công</button><button class=\"btn-cancel\" onclick=\"simulate(false)\">Huỷ thanh toán</button></div>"
                : "    <div class=\"msg\">Giao dịch đã được xử lý xong.</div>")
            .AppendLine("    <div id=\"statusMsg\" class=\"msg\"></div>")
            .AppendLine("  </div>")
            .AppendLine("  <script>")
            .AppendLine("    async function simulate(success) {")
            .AppendLine($"      const res = await fetch('/api/v1/payments/sandbox/simulate', {{ method: 'POST', headers: {{ 'Content-Type': 'application/json' }}, body: JSON.stringify({{ orderCode: {order.OrderCode}, success }}) }});")
            .AppendLine("      const body = await res.json();")
            .AppendLine("      document.getElementById('statusMsg').textContent = body.message || 'Đã xử lý';")
            .AppendLine("      if (res.ok) setTimeout(() => location.reload(), 600);")
            .AppendLine("    }")
            .AppendLine("  </script>")
            .AppendLine("</body>")
            .AppendLine("</html>")
            .ToString();

        return Content(html, "text/html", Encoding.UTF8);
    }
}

public record CreatePaymentApiRequest(
    Guid? MemberId,
    decimal Amount,
    string? Description,
    string? BuyerName,
    string? BuyerEmail,
    string? BuyerPhone);

public record SimulateSandboxPaymentRequest(
    long OrderCode,
    bool Success = true);
