using GymX.Application.Common.Interfaces;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace GymX.Infrastructure.Services;

public class ViolationSuspensionExpiryService(
    IServiceScopeFactory scopeFactory,
    ILogger<ViolationSuspensionExpiryService> logger) : BackgroundService
{
    private static readonly TimeSpan PollInterval = TimeSpan.FromMinutes(15);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await ProcessSafeAsync(stoppingToken);

        using var timer = new PeriodicTimer(PollInterval);
        while (!stoppingToken.IsCancellationRequested && await timer.WaitForNextTickAsync(stoppingToken))
        {
            await ProcessSafeAsync(stoppingToken);
        }
    }

    private async Task ProcessSafeAsync(CancellationToken cancellationToken)
    {
        try
        {
            using var scope = scopeFactory.CreateScope();
            var enforcementService = scope.ServiceProvider.GetRequiredService<IMemberViolationEnforcementService>();
            var unlockedCount = await enforcementService.AutoUnlockExpiredSuspensionsAsync(cancellationToken);
            if (unlockedCount > 0)
            {
                logger.LogInformation("Đã tự động mở khóa {Count} tài khoản hội viên hết thời hạn tạm ngưng.", unlockedCount);
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            return;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Lỗi khi kiểm tra và mở khóa tự động tài khoản hội viên hết hạn tạm ngưng.");
        }
    }
}
