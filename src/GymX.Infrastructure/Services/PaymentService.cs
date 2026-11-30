using System.Text.Json;
using GymX.Application.Common.Interfaces;
using GymX.Domain.Common.Models;
using GymX.Infrastructure.Options;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using PayOS;
using PayOS.Models.V2.PaymentRequests;
using PayOS.Models.Webhooks;

namespace GymX.Infrastructure.Services;

public class PaymentService(
    PayOSClient payOSClient,
    IOptions<GymX.Infrastructure.Options.PayOSOptions> options,
    ILogger<PaymentService> logger) : IPaymentService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private readonly GymX.Infrastructure.Options.PayOSOptions _options = options.Value;

    public async Task<Result<CreatePaymentResponse>> CreatePaymentLinkAsync(
        CreatePaymentRequest request,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var description = request.Description.Length > 25
                ? request.Description[..25]
                : request.Description;

            var expiresAtUtc = _options.QrExpirationSeconds > 0
                ? DateTimeOffset.UtcNow.AddSeconds(_options.QrExpirationSeconds)
                : (DateTimeOffset?)null;

            var paymentRequest = new CreatePaymentLinkRequest
            {
                OrderCode = request.OrderCode,
                Amount = (int)request.Amount,
                Description = description,
                CancelUrl = _options.CancelUrl,
                ReturnUrl = _options.ReturnUrl,
                BuyerName = request.BuyerName,
                BuyerEmail = request.BuyerEmail,
                BuyerPhone = request.BuyerPhone,
                ExpiredAt = expiresAtUtc?.ToUnixTimeSeconds()
            };

            var paymentLink = await payOSClient.PaymentRequests.CreateAsync(paymentRequest);

            logger.LogInformation(
                "Tạo link thanh toán PayOS thành công. OrderCode: {OrderCode}, PaymentLinkId: {PaymentLinkId}",
                request.OrderCode,
                paymentLink.PaymentLinkId);

            return Result<CreatePaymentResponse>.Success(new CreatePaymentResponse(
                CheckoutUrl: paymentLink.CheckoutUrl,
                QrCode: paymentLink.QrCode,
                PaymentLinkId: paymentLink.PaymentLinkId,
                OrderCode: paymentLink.OrderCode,
                ExpiresAt: expiresAtUtc?.UtcDateTime));
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Lỗi khi tạo link thanh toán PayOS. OrderCode: {OrderCode}", request.OrderCode);
            return Result<CreatePaymentResponse>.Failure(Error.Failure("Payment.CreateFailed", $"Lỗi PayOS: {ex.Message}"));
        }
    }

    public async Task<Result<string>> GetPaymentStatusAsync(
        long orderCode,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var paymentLinkInfo = await payOSClient.PaymentRequests.GetAsync(orderCode);
            return Result<string>.Success(paymentLinkInfo.Status.ToString());
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Lỗi kiểm tra trạng thái thanh toán PayOS. OrderCode: {OrderCode}", orderCode);
            return Result<string>.Failure(Error.Failure("Payment.GetStatusFailed", $"Lỗi PayOS: {ex.Message}"));
        }
    }

    public async Task<Result<bool>> CancelPaymentAsync(
        long orderCode,
        CancellationToken cancellationToken = default)
    {
        try
        {
            await payOSClient.PaymentRequests.CancelAsync(orderCode, "Cancelled by user");
            logger.LogInformation("Đã huỷ đơn hàng PayOS. OrderCode: {OrderCode}", orderCode);
            return Result<bool>.Success(true);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Lỗi khi huỷ đơn hàng PayOS. OrderCode: {OrderCode}", orderCode);
            return Result<bool>.Failure(Error.Failure("Payment.CancelFailed", $"Lỗi PayOS: {ex.Message}"));
        }
    }

    public async Task<Result<PaymentWebhookVerificationResult>> VerifyWebhookAsync(
        string rawPayload,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var webhookBody = JsonSerializer.Deserialize<Webhook>(rawPayload, JsonOptions);
            if (webhookBody is null)
            {
                return Result<PaymentWebhookVerificationResult>.Failure(
                    Error.Validation("Payment.InvalidWebhook", "Payload webhook không hợp lệ."));
            }

            var webhookData = await payOSClient.Webhooks.VerifyAsync(webhookBody);
            var isSuccess = string.Equals(webhookData.Code, "00", StringComparison.OrdinalIgnoreCase);

            return Result<PaymentWebhookVerificationResult>.Success(new PaymentWebhookVerificationResult(
                OrderCode: webhookData.OrderCode,
                Success: isSuccess,
                GatewayStatus: isSuccess ? "PAID" : "CANCELLED"));
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Lỗi xác thực chữ ký webhook PayOS.");
            return Result<PaymentWebhookVerificationResult>.Failure(
                Error.Validation("Payment.WebhookVerificationFailed", ex.Message));
        }
    }
}
