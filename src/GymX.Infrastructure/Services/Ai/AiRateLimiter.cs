using System.Security.Cryptography;
using System.Text;
using GymX.Application.Common.Interfaces.Ai;
using GymX.Domain.Constants;

namespace GymX.Infrastructure.Services.Ai;

public sealed class AiRateLimiter(IAiCacheStore cacheStore) : IAiRateLimiter
{
    public async Task<bool> IsLimitExceededAsync(string clientIp, CancellationToken cancellationToken = default)
    {
        var safeIp = string.IsNullOrWhiteSpace(clientIp) ? "unknown" : clientIp.Trim();
        var ipHash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(safeIp)))[..12].ToLowerInvariant();
        var minuteBucket = DateTime.UtcNow.ToString("yyyyMMddHHmm");
        var dayBucket = DateTime.UtcNow.ToString("yyyyMMdd");

        var minuteCount = await cacheStore.IncrementWindowAsync(
            $"{AiConsultationDefaults.RateLimitMinutePrefix}{ipHash}:{minuteBucket}",
            TimeSpan.FromMinutes(1),
            cancellationToken);
        if (minuteCount > AiConsultationDefaults.MinuteRateLimit)
        {
            return true;
        }

        var dayCount = await cacheStore.IncrementWindowAsync(
            $"{AiConsultationDefaults.RateLimitDayPrefix}{ipHash}:{dayBucket}",
            TimeSpan.FromDays(1),
            cancellationToken);

        return dayCount > AiConsultationDefaults.DayRateLimit;
    }
}
