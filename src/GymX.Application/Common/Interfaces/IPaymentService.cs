using GymX.Domain.Common.Models;

namespace GymX.Application.Common.Interfaces;

public interface IPaymentService
{
    Task<Result<CreatePaymentResponse>> CreatePaymentLinkAsync(
        CreatePaymentRequest request,
        CancellationToken cancellationToken = default);

    Task<Result<string>> GetPaymentStatusAsync(
        long orderCode,
        CancellationToken cancellationToken = default);

    Task<Result<bool>> CancelPaymentAsync(
        long orderCode,
        CancellationToken cancellationToken = default);

    Task<Result<PaymentWebhookVerificationResult>> VerifyWebhookAsync(
        string rawPayload,
        CancellationToken cancellationToken = default);
}

public record CreatePaymentRequest(
    long OrderCode,
    decimal Amount,
    string Description,
    string? BuyerName = null,
    string? BuyerEmail = null,
    string? BuyerPhone = null);

public record CreatePaymentResponse(
    string CheckoutUrl,
    string QrCode,
    string PaymentLinkId,
    long OrderCode,
    DateTime? ExpiresAt = null);

public record PaymentWebhookVerificationResult(
    long OrderCode,
    bool Success,
    string GatewayStatus);
