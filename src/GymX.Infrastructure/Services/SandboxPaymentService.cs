using System.Text.Json;
using GymX.Application.Common.Interfaces;
using GymX.Application.Common.Interfaces.Repositories;
using GymX.Domain.Common.Models;
using GymX.Domain.Constants;
using GymX.Infrastructure.Options;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace GymX.Infrastructure.Services;

public class SandboxPaymentService(
    IInvoiceRepository invoiceRepository,
    IOptions<PayOSOptions> options,
    ILogger<SandboxPaymentService> logger) : IPaymentService
{
    private readonly PayOSOptions _options = options.Value;

    public Task<Result<CreatePaymentResponse>> CreatePaymentLinkAsync(
        CreatePaymentRequest request,
        CancellationToken cancellationToken = default)
    {
        var baseUrl = string.IsNullOrWhiteSpace(_options.SandboxBaseUrl)
            ? "http://localhost:5113"
            : _options.SandboxBaseUrl.TrimEnd('/');

        var checkoutUrl = $"{baseUrl}/api/v1/payments/sandbox/checkout?orderCode={request.OrderCode}";
        var qrCode = $"SANDBOX-VIETQR|{request.OrderCode}|{(long)request.Amount}|{request.Description}";
        var paymentLinkId = $"SANDBOX-{request.OrderCode}";

        logger.LogInformation(
            "Tạo link thanh toán Sandbox thành công. OrderCode: {OrderCode}, Amount: {Amount}",
            request.OrderCode,
            request.Amount);

        var expiresAt = _options.QrExpirationSeconds > 0
            ? DateTime.UtcNow.AddSeconds(_options.QrExpirationSeconds)
            : (DateTime?)null;

        return Task.FromResult(Result<CreatePaymentResponse>.Success(new CreatePaymentResponse(
            CheckoutUrl: checkoutUrl,
            QrCode: qrCode,
            PaymentLinkId: paymentLinkId,
            OrderCode: request.OrderCode,
            ExpiresAt: expiresAt)));
    }

    public async Task<Result<string>> GetPaymentStatusAsync(
        long orderCode,
        CancellationToken cancellationToken = default)
    {
        var orderCodeText = orderCode.ToString();
        var payment = await invoiceRepository.GetPaymentByGatewayRefAsync(orderCodeText, cancellationToken);
        var invoice = payment is not null
            ? await invoiceRepository.GetByIdAsync(payment.InvoiceId, cancellationToken)
            : await invoiceRepository.GetByInvoiceNumberAsync(orderCodeText, cancellationToken);

        if (invoice is null)
        {
            return Result<string>.Failure(Error.NotFound("Invoice.NotFound", "Không tìm thấy giao dịch sandbox."));
        }

        var isExpired = invoice.Status == InvoiceStatus.Pending
            && payment?.ExpiresAt is not null
            && DateTime.UtcNow >= payment.ExpiresAt.Value;

        var gatewayStatus = invoice.Status switch
        {
            InvoiceStatus.Paid => "PAID",
            InvoiceStatus.Cancelled => "CANCELLED",
            InvoiceStatus.Failed => "FAILED",
            _ => isExpired ? "EXPIRED" : "PENDING"
        };

        return Result<string>.Success(gatewayStatus);
    }

    public Task<Result<bool>> CancelPaymentAsync(
        long orderCode,
        CancellationToken cancellationToken = default)
    {
        logger.LogInformation("Đã huỷ giao dịch Sandbox. OrderCode: {OrderCode}", orderCode);
        return Task.FromResult(Result<bool>.Success(true));
    }

    public Task<Result<PaymentWebhookVerificationResult>> VerifyWebhookAsync(
        string rawPayload,
        CancellationToken cancellationToken = default)
    {
        try
        {
            using var document = JsonDocument.Parse(rawPayload);
            var root = document.RootElement;

            long orderCode = 0;
            bool isSuccess = false;

            if (root.TryGetProperty("data", out var dataElement) && dataElement.ValueKind == JsonValueKind.Object)
            {
                if (dataElement.TryGetProperty("orderCode", out var nestedOrderCode))
                {
                    orderCode = nestedOrderCode.GetInt64();
                }

                if (dataElement.TryGetProperty("code", out var nestedCode))
                {
                    isSuccess = string.Equals(nestedCode.GetString(), "00", StringComparison.OrdinalIgnoreCase);
                }
            }

            if (orderCode == 0 && root.TryGetProperty("orderCode", out var rootOrderCode))
            {
                orderCode = rootOrderCode.GetInt64();
            }

            if (root.TryGetProperty("success", out var successElement) &&
                (successElement.ValueKind == JsonValueKind.True || successElement.ValueKind == JsonValueKind.False))
            {
                isSuccess = successElement.GetBoolean();
            }
            else if (root.TryGetProperty("code", out var rootCode))
            {
                isSuccess = string.Equals(rootCode.GetString(), "00", StringComparison.OrdinalIgnoreCase);
            }

            if (orderCode <= 0)
            {
                return Task.FromResult(Result<PaymentWebhookVerificationResult>.Failure(
                    Error.Validation("Payment.InvalidWebhook", "Thiếu orderCode trong payload webhook sandbox.")));
            }

            return Task.FromResult(Result<PaymentWebhookVerificationResult>.Success(new PaymentWebhookVerificationResult(
                OrderCode: orderCode,
                Success: isSuccess,
                GatewayStatus: isSuccess ? "PAID" : "CANCELLED")));
        }
        catch (JsonException ex)
        {
            return Task.FromResult(Result<PaymentWebhookVerificationResult>.Failure(
                Error.Validation("Payment.InvalidWebhook", $"JSON webhook không hợp lệ: {ex.Message}")));
        }
    }
}

