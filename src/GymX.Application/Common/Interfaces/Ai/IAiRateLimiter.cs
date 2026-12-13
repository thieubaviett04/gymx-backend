namespace GymX.Application.Common.Interfaces.Ai;

public interface IAiRateLimiter
{
    Task<bool> IsLimitExceededAsync(string clientIp, CancellationToken cancellationToken = default);
}
