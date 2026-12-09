using GymX.Application.Common.Interfaces;
using GymX.Infrastructure.Hubs;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Logging;

namespace GymX.Infrastructure.Services;

public sealed class SignalRAnalyticsRealtimeNotifier(
    IHubContext<NotificationHub> hubContext,
    ILogger<SignalRAnalyticsRealtimeNotifier> logger) : IAnalyticsRealtimeNotifier
{
    public async Task NotifyAnalyticsUpdatedAsync(string scope, CancellationToken cancellationToken = default)
    {
        try
        {
            await hubContext.Clients.All.SendAsync(
                "AnalyticsUpdated",
                new
                {
                    scope,
                    updatedAtUtc = DateTime.UtcNow
                },
                cancellationToken);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Không thể phát sự kiện AnalyticsUpdated ({Scope}).", scope);
        }
    }
}
