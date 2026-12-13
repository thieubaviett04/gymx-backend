namespace GymX.Application.Common.Interfaces.Ai;

public interface IAiCacheStore
{
    Task<T?> GetAsync<T>(string key, CancellationToken cancellationToken = default);
    Task SetAsync<T>(string key, T value, TimeSpan ttl, CancellationToken cancellationToken = default);
    Task<long> IncrementWindowAsync(string key, TimeSpan window, CancellationToken cancellationToken = default);
    Task PushTraceAsync<T>(string listKey, T entry, int maxItems = 500, CancellationToken cancellationToken = default);
    Task RemoveAsync(string key, CancellationToken cancellationToken = default);
}
