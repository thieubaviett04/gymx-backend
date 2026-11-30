namespace GymX.Application.Common.Interfaces;

public interface IPaymentNotifier
{
    Task NotifyPaymentSuccessAsync(
        long orderCode,
        PaymentNotificationPayload payload,
        CancellationToken cancellationToken = default);

    Task NotifyPaymentCancelledAsync(
        long orderCode,
        PaymentNotificationPayload payload,
        CancellationToken cancellationToken = default);
}

public record PaymentNotificationPayload(
    long OrderCode,
    Guid InvoiceId,
    string InvoiceNumber,
    string Status,
    string ReferenceType,
    Guid ReferenceId,
    decimal Amount,
    DateTime? PaidAt);

