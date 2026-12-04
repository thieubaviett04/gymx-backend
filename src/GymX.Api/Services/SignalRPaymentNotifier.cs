using GymX.Api.Hubs;
using GymX.Application.Common.Interfaces;
using Microsoft.AspNetCore.SignalR;

namespace GymX.Api.Services;

public class SignalRPaymentNotifier(IHubContext<PaymentHub> hubContext) : IPaymentNotifier
{
    public async Task NotifyPaymentSuccessAsync(
        long orderCode,
        PaymentNotificationPayload payload,
        CancellationToken cancellationToken = default)
    {
        await hubContext.Clients
            .Groups([$"order-{orderCode}", PaymentHub.AdminPaymentsGroup])
            .SendAsync("PaymentSuccess", payload, cancellationToken);
    }

    public async Task NotifyPaymentCancelledAsync(
        long orderCode,
        PaymentNotificationPayload payload,
        CancellationToken cancellationToken = default)
    {
        await hubContext.Clients
            .Groups([$"order-{orderCode}", PaymentHub.AdminPaymentsGroup])
            .SendAsync("PaymentCancelled", payload, cancellationToken);
    }
}

