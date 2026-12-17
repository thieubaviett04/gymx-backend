namespace GymX.Infrastructure.Services;

public interface IAnalyticsRealtimeNotifier
{
    Task NotifyAnalyticsUpdatedAsync(string scope, CancellationToken cancellationToken = default);
}
