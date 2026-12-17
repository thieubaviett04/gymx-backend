namespace GymX.Infrastructure.Services.Ai;

public interface IAiRateLimiter
{
    Task<bool> IsLimitExceededAsync(string clientIp, CancellationToken cancellationToken = default);
}
