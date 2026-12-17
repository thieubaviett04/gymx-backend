using GymX.Domain.Constants;
using GymX.Domain.Constants.Contracts;
using GymX.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace GymX.Infrastructure.Services;

public sealed class ScheduledContractTicketService(
    IServiceScopeFactory scopeFactory,
    ILogger<ScheduledContractTicketService> logger) : BackgroundService
{
    private static readonly TimeSpan PollInterval = TimeSpan.FromMinutes(1);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await RunSafeAsync(stoppingToken);

        using var timer = new PeriodicTimer(PollInterval);
        while (!stoppingToken.IsCancellationRequested && await timer.WaitForNextTickAsync(stoppingToken))
        {
            await RunSafeAsync(stoppingToken);
        }
    }

    private async Task RunSafeAsync(CancellationToken cancellationToken)
    {
        try
        {
            await ActivateDueScheduledTicketsAsync(cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Lỗi khi tự động kích hoạt phiếu bảo lưu / gia hạn đến hạn.");
        }
    }

    private async Task ActivateDueScheduledTicketsAsync(CancellationToken cancellationToken)
    {
        using var scope = scopeFactory.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var todayVn = DateOnly.FromDateTime(DateTime.UtcNow.AddHours(7));
        var hasChanges = false;

        var dueFreezes = await dbContext.MemberPackageFreezeHistories
            .Where(f => f.Status == FreezeTicketStatus.Scheduled && f.FreezeStartDate <= todayVn)
            .OrderBy(f => f.FreezeStartDate)
            .ThenBy(f => f.CreatedDate)
            .ToListAsync(cancellationToken);

        foreach (var freezeTicket in dueFreezes)
        {
            var memberPackage = await dbContext.MemberPackages
                .FirstOrDefaultAsync(mp => mp.Id == freezeTicket.MemberPackageId, cancellationToken);
            if (memberPackage is null || memberPackage.Status != MemberPackageStatus.Active)
            {
                continue;
            }

            memberPackage.Suspend(
                freezeTicket.ResumeDate,
                freezeTicket.Reason,
                freezeTicket.FreezeStartDate,
                freezeTicket.TotalAmount,
                freezeTicket.TicketCode,
                freezeTicket.Note);
            memberPackage.AdjustDatesForFreeze(freezeTicket.FreezeDays);
            freezeTicket.MarkActive(freezeTicket.PaidAmount, freezeTicket.FreezeDays, FreezeTicketStatus.Active);
            hasChanges = true;
        }

        var dueRenewals = await dbContext.MemberPackageRenewalHistories
            .Where(r => r.Status == RenewalTicketStatus.Scheduled && r.ExtensionDate <= todayVn)
            .OrderBy(r => r.ExtensionDate)
            .ThenBy(r => r.CreatedDate)
            .ToListAsync(cancellationToken);

        foreach (var renewalTicket in dueRenewals)
        {
            var memberPackage = await dbContext.MemberPackages
                .FirstOrDefaultAsync(mp => mp.Id == renewalTicket.MemberPackageId, cancellationToken);
            if (memberPackage is null ||
                memberPackage.Status == MemberPackageStatus.Cancelled ||
                memberPackage.Status == MemberPackageStatus.Locked ||
                memberPackage.Status == MemberPackageStatus.TransferredOut ||
                memberPackage.Status == MemberPackageStatus.PendingSignature ||
                memberPackage.Status == MemberPackageStatus.PendingPayment)
            {
                continue;
            }

            var preVat = Math.Max(0m, renewalTicket.TotalAmount - renewalTicket.VatAmount);
            int? addedSessions = renewalTicket.AddedSessions > 0 ? renewalTicket.AddedSessions : null;
            memberPackage.Renew(renewalTicket.NewEndDate, addedSessions, preVat, renewalTicket.VatAmount);
            memberPackage.RecordRenewalMetadata(renewalTicket.TicketCode, renewalTicket.Note);
            renewalTicket.MarkActive(renewalTicket.PaidAmount);
            hasChanges = true;
        }

        if (hasChanges)
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }
    }
}
