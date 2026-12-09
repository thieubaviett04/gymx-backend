namespace GymX.Application.Common.Interfaces;

public interface IAnalyticsRealtimeNotifier
{
    Task NotifyAnalyticsUpdatedAsync(string scope, CancellationToken cancellationToken = default);
}
