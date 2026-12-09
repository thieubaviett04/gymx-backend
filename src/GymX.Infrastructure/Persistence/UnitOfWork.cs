using GymX.Application.Common.Interfaces;
using GymX.Domain.Entities.Employees;
using GymX.Domain.Entities.Finance;
using GymX.Domain.Entities.Members;
using GymX.Domain.Entities.Packages;
using GymX.Domain.Entities.Payroll;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace GymX.Infrastructure.Persistence
{
    public class UnitOfWork(
        ApplicationDbContext context,
        IAnalyticsRealtimeNotifier? analyticsNotifier = null) : IUnitOfWork
    {
        private IDbContextTransaction? currentTransaction;
        private int transactionDepth;
        private string? pendingAnalyticsScope;

        public async Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
        {
            var detectedScope = DetectAnalyticsScope();
            var result = await context.SaveChangesAsync(cancellationToken);

            if (detectedScope is not null)
            {
                if (transactionDepth > 0 || currentTransaction is not null)
                {
                    pendingAnalyticsScope = MergeScope(pendingAnalyticsScope, detectedScope);
                }
                else if (analyticsNotifier is not null)
                {
                    await analyticsNotifier.NotifyAnalyticsUpdatedAsync(detectedScope, cancellationToken);
                }
            }

            return result;
        }

        public async Task BeginTransactionAsync(CancellationToken cancellationToken = default)
        {
            if (currentTransaction is not null) return;
            currentTransaction = await context.Database.BeginTransactionAsync(cancellationToken);
        }

        public async Task CommitTransactionAsync(CancellationToken cancellationToken = default)
        {
            var committed = false;
            try
            {
                if (currentTransaction is not null)
                {
                    await currentTransaction.CommitAsync(cancellationToken);
                    committed = true;
                }
            }
            catch
            {
                if (currentTransaction is not null) await currentTransaction.RollbackAsync(cancellationToken);
                pendingAnalyticsScope = null;
            }
            finally
            {
                if (currentTransaction is not null)
                    await currentTransaction.DisposeAsync();
                currentTransaction = null;
            }

            if (committed && pendingAnalyticsScope is not null)
            {
                var scope = pendingAnalyticsScope;
                pendingAnalyticsScope = null;
                if (analyticsNotifier is not null)
                {
                    await analyticsNotifier.NotifyAnalyticsUpdatedAsync(scope, cancellationToken);
                }
            }
        }

        public async Task RollbackTransactionAsync(CancellationToken cancellationToken = default)
        {
            try
            {
                pendingAnalyticsScope = null;
                if (currentTransaction is not null) await currentTransaction.RollbackAsync(cancellationToken);
            }
            finally
            {
                if (currentTransaction is not null)
                    await currentTransaction.DisposeAsync();
                currentTransaction = null;
            }
        }

        public async Task ExecuteInTransactionAsync(Func<Task> action, CancellationToken cancellationToken = default)
        {
            var strategy = context.Database.CreateExecutionStrategy();
            await strategy.ExecuteAsync(async () =>
            {
                transactionDepth++;
                try
                {
                    await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
                    await action();
                    await transaction.CommitAsync(cancellationToken);
                }
                catch
                {
                    if (transactionDepth == 1)
                    {
                        pendingAnalyticsScope = null;
                    }
                    throw;
                }
                finally
                {
                    transactionDepth--;
                }

                if (transactionDepth == 0 && pendingAnalyticsScope is not null)
                {
                    var scope = pendingAnalyticsScope;
                    pendingAnalyticsScope = null;
                    if (analyticsNotifier is not null)
                    {
                        await analyticsNotifier.NotifyAnalyticsUpdatedAsync(scope, cancellationToken);
                    }
                }
            });
        }

        private string? DetectAnalyticsScope()
        {
            var hasRevenueChange = false;
            var hasDashboardChange = false;

            foreach (var entry in context.ChangeTracker.Entries())
            {
                if (entry.State is not (EntityState.Added or EntityState.Modified or EntityState.Deleted))
                {
                    continue;
                }

                if (entry.Entity is Invoice or Payment or Expense or DayTicket or MemberPackage)
                {
                    hasRevenueChange = true;
                }
                else if (entry.Entity is Employee or Package or Violation)
                {
                    hasDashboardChange = true;
                }
            }

            if (hasRevenueChange) return "all";
            if (hasDashboardChange) return "dashboard";
            return null;
        }

        private static string MergeScope(string? current, string next)
        {
            if (current == "all" || next == "all") return "all";
            return next;
        }
    }
}
