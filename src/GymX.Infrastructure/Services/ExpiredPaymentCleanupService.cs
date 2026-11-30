using GymX.Application.Common.Interfaces;
using GymX.Application.Common.Interfaces.Repositories;
using GymX.Application.Modules.Payments.Commands.HandleWebhook;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace GymX.Infrastructure.Services;

public class ExpiredPaymentCleanupService(
    IServiceScopeFactory scopeFactory,
    ILogger<ExpiredPaymentCleanupService> logger) : BackgroundService
{
    private static readonly TimeSpan PollInterval = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan GatewayGracePeriod = TimeSpan.FromSeconds(5);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(PollInterval);

        while (!stoppingToken.IsCancellationRequested && await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                await ProcessExpiredPaymentsAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Lỗi khi quét các giao dịch thanh toán QR quá hạn.");
            }
        }
    }

    private async Task ProcessExpiredPaymentsAsync(CancellationToken cancellationToken)
    {
        using var scope = scopeFactory.CreateScope();
        var invoiceRepository = scope.ServiceProvider.GetRequiredService<IInvoiceRepository>();
        var paymentService = scope.ServiceProvider.GetRequiredService<IPaymentService>();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();

        var nowUtc = DateTime.UtcNow;
        var expiredPayments = await invoiceRepository.GetExpiredPendingPaymentsAsync(nowUtc, cancellationToken);
        if (expiredPayments.Count == 0)
        {
            return;
        }

        foreach (var payment in expiredPayments)
        {
            if (!long.TryParse(payment.GatewayTransactionRef, out var orderCode))
            {
                continue;
            }

            try
            {
                var statusResult = await paymentService.GetPaymentStatusAsync(orderCode, cancellationToken);
                if (!statusResult.IsSuccess)
                {
                    logger.LogWarning(
                        "Không thể kiểm tra trạng thái cổng thanh toán cho OrderCode {OrderCode}: {Error}",
                        orderCode,
                        statusResult.Error.Description);
                    continue;
                }

                var gatewayStatus = statusResult.Value;
                if (string.Equals(gatewayStatus, "PAID", StringComparison.OrdinalIgnoreCase))
                {
                    await sender.Send(new HandlePaymentWebhookCommand(orderCode, true), cancellationToken);
                    continue;
                }

                var isGatewayTerminal =
                    string.Equals(gatewayStatus, "CANCELLED", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(gatewayStatus, "EXPIRED", StringComparison.OrdinalIgnoreCase);

                if (isGatewayTerminal)
                {
                    await sender.Send(new HandlePaymentWebhookCommand(orderCode, false), cancellationToken);
                    continue;
                }

                if (payment.ExpiresAt.HasValue && nowUtc >= payment.ExpiresAt.Value.Add(GatewayGracePeriod))
                {
                    await paymentService.CancelPaymentAsync(orderCode, cancellationToken);
                    await sender.Send(new HandlePaymentWebhookCommand(orderCode, false), cancellationToken);
                }
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Lỗi khi xử lý giao dịch QR quá hạn. OrderCode: {OrderCode}", orderCode);
            }
        }
    }
}

