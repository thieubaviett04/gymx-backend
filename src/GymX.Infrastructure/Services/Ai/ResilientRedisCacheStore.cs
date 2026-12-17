using System.Text.Json;
using GymX.Application.Common.Interfaces.Ai;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using StackExchange.Redis;

namespace GymX.Infrastructure.Services.Ai;

public sealed class ResilientRedisCacheStore(
    IMemoryCache memoryCache,
    ILogger<ResilientRedisCacheStore> logger,
    IConnectionMultiplexer? redisConnection = null)
    : IAiCacheStore
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private readonly object memoryLock = new();

    private IDatabase? GetRedisDatabase()
    {
        if (redisConnection is null || !redisConnection.IsConnected)
        {
            return null;
        }

        return redisConnection.GetDatabase();
    }

    public async Task<T?> GetAsync<T>(string key, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var redisDatabase = GetRedisDatabase();
        if (redisDatabase is not null)
        {
            try
            {
                var redisValue = await redisDatabase.StringGetAsync(key);
                if (redisValue.HasValue)
                {
                    return JsonSerializer.Deserialize<T>(redisValue.ToString(), JsonOptions);
                }

                return default;
            }
            catch (Exception exception)
            {
                logger.LogWarning(exception, "Redis GET failed for key {Key}; falling back to MemoryCache.", key);
            }
        }

        return memoryCache.TryGetValue(key, out T? cached) ? cached : default;
    }

    public async Task SetAsync<T>(string key, T value, TimeSpan ttl, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        memoryCache.Set(key, value, ttl);

        var redisDatabase = GetRedisDatabase();
        if (redisDatabase is not null)
        {
            try
            {
                var serialized = JsonSerializer.Serialize(value, JsonOptions);
                await redisDatabase.StringSetAsync(key, serialized, ttl);
            }
            catch (Exception exception)
            {
                logger.LogWarning(exception, "Redis SET failed for key {Key}; kept in MemoryCache.", key);
            }
        }
    }

    public async Task<long> IncrementWindowAsync(string key, TimeSpan window, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var redisDatabase = GetRedisDatabase();
        if (redisDatabase is not null)
        {
            try
            {
                var count = await redisDatabase.StringIncrementAsync(key);
                if (count == 1)
                {
                    await redisDatabase.KeyExpireAsync(key, window);
                }

                return count;
            }
            catch (Exception exception)
            {
                logger.LogWarning(exception, "Redis INCR failed for key {Key}; falling back to MemoryCache.", key);
            }
        }

        lock (memoryLock)
        {
            var current = memoryCache.TryGetValue(key, out long existing) ? existing : 0L;
            var next = current + 1L;
            memoryCache.Set(key, next, window);
            return next;
        }
    }

    public async Task PushTraceAsync<T>(string listKey, T entry, int maxItems = 500, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var redisDatabase = GetRedisDatabase();
        if (redisDatabase is not null)
        {
            try
            {
                var serialized = JsonSerializer.Serialize(entry, JsonOptions);
                await redisDatabase.ListLeftPushAsync(listKey, serialized);
                await redisDatabase.ListTrimAsync(listKey, 0, Math.Max(0, maxItems - 1));
                return;
            }
            catch (Exception exception)
            {
                logger.LogWarning(exception, "Redis LPUSH failed for trace list {Key}.", listKey);
            }
        }

        lock (memoryLock)
        {
            var traces = memoryCache.TryGetValue(listKey, out List<T>? existingList) && existingList is not null
                ? existingList
                : [];
            traces.Insert(0, entry);
            if (traces.Count > maxItems)
            {
                traces.RemoveRange(maxItems, traces.Count - maxItems);
            }

            memoryCache.Set(listKey, traces, TimeSpan.FromHours(12));
        }
    }

    public async Task RemoveAsync(string key, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        memoryCache.Remove(key);

        var redisDatabase = GetRedisDatabase();
        if (redisDatabase is not null)
        {
            try
            {
                await redisDatabase.KeyDeleteAsync(key);
            }
            catch (Exception exception)
            {
                logger.LogWarning(exception, "Redis DEL failed for key {Key}.", key);
            }
        }
    }
}
