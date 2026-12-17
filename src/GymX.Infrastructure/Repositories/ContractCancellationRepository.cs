using GymX.Application.Common.Interfaces.Repositories;
using GymX.Application.Modules.ContractCancellations.DTOs.Response;
using GymX.Application.Modules.Contracts.DTOs.Response;
using GymX.Domain.Common.Models;
using GymX.Domain.Constants;
using GymX.Domain.Constants.Contracts;
using GymX.Domain.Entities.Members;
using GymX.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace GymX.Infrastructure.Repositories;

public sealed class ContractCancellationRepository(ApplicationDbContext context)
    : GenericRepository<MemberPackageCancellationHistory>(context), IContractCancellationRepository
{
    public async Task<PagedResult<CancellationTicketSummaryDto>> GetCancellationTicketsPagedAsync(
        string? search,
        string? status,
        DateOnly? fromDate,
        DateOnly? toDate,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        var query = from c in Context.MemberPackageCancellationHistories.AsNoTracking()
                    where c.Status != GymX.Domain.Constants.Contracts.CancellationTicketStatus.Deleted
                    join mp in Context.MemberPackages.AsNoTracking() on c.MemberPackageId equals mp.Id
                    join m in Context.Members.AsNoTracking() on c.MemberId equals m.Id
                    join u in Context.Users.AsNoTracking() on m.UserId equals u.Id
                    join p in Context.Packages.AsNoTracking() on mp.PackageId equals p.Id
                    join su in Context.Users.AsNoTracking() on c.SalesEmployeeId equals su.Id into salesUsers
                    from salesUser in salesUsers.DefaultIfEmpty()
                    select new
                    {
                        c.Id,
                        c.TicketCode,
                        c.MemberPackageId,
                        mp.ContractNumber,
                        c.MemberId,
                        m.MemberCode,
                        MemberName = u.FullName,
                        MemberPhone = u.PhoneNumber,
                        PackageName = p.Name,
                        c.CancelDate,
                        c.TotalPaidSnapshot,
                        c.UsedValueSnapshot,
                        c.CancelFee,
                        c.NetCollectableFee,
                        c.PaidAmount,
                        c.PaymentMethod,
                        c.InvoiceId,
                        c.RefundAmount,
                        c.RefundDate,
                        c.Reason,
                        c.Status,
                        c.SalesEmployeeId,
                        SalesEmployeeName = salesUser != null ? salesUser.FullName : null,
                        c.CreatedByName,
                        c.CreatedDate
                    };

        if (!string.IsNullOrWhiteSpace(search))
        {
            var pattern = $"%{search.Trim()}%";
            query = query.Where(x =>
                EF.Functions.ILike(x.TicketCode, pattern) ||
                (x.ContractNumber != null && EF.Functions.ILike(x.ContractNumber, pattern)) ||
                EF.Functions.ILike(x.MemberName, pattern) ||
                EF.Functions.ILike(x.MemberCode, pattern) ||
                (x.MemberPhone != null && EF.Functions.ILike(x.MemberPhone, pattern)));
        }

        if (!string.IsNullOrWhiteSpace(status))
        {
            var normalized = status.Trim().ToUpperInvariant();
            query = query.Where(x => x.Status == normalized);
        }

        if (fromDate.HasValue)
            query = query.Where(x => x.CancelDate >= fromDate.Value);
        if (toDate.HasValue)
            query = query.Where(x => x.CancelDate <= toDate.Value);

        var totalCount = await query.CountAsync(cancellationToken);
        var rows = await query
            .OrderByDescending(x => x.CreatedDate)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        var items = rows.Select(x => new CancellationTicketSummaryDto
        {
            Id = x.Id,
            TicketCode = x.TicketCode,
            MemberPackageId = x.MemberPackageId,
            ContractNumber = x.ContractNumber,
            MemberId = x.MemberId,
            MemberCode = x.MemberCode,
            MemberName = x.MemberName,
            MemberPhone = x.MemberPhone,
            PackageName = x.PackageName,
            CancelDate = x.CancelDate.ToString("yyyy-MM-dd"),
            TotalPaidSnapshot = x.TotalPaidSnapshot,
            UsedValueSnapshot = x.UsedValueSnapshot,
            CancelFee = x.CancelFee,
            NetCollectableFee = x.NetCollectableFee,
            PaidAmount = x.PaidAmount,
            PaymentMethod = x.PaymentMethod,
            InvoiceId = x.InvoiceId,
            RefundAmount = x.RefundAmount,
            RefundDate = x.RefundDate?.ToString("yyyy-MM-dd"),
            Reason = x.Reason,
            Status = x.Status,
            SalesEmployeeId = x.SalesEmployeeId,
            SalesEmployeeName = x.SalesEmployeeName,
            CreatedByName = x.CreatedByName,
            CreatedDate = x.CreatedDate
        }).ToList();

        return new PagedResult<CancellationTicketSummaryDto>(items, totalCount, page, pageSize);
    }

    public async Task<CancellationTicketDetailDto?> GetCancellationTicketDetailAsync(Guid ticketId, CancellationToken cancellationToken = default)
    {
        var row = await (from c in Context.MemberPackageCancellationHistories.AsNoTracking()
                         where c.Id == ticketId
                         join mp in Context.MemberPackages.AsNoTracking() on c.MemberPackageId equals mp.Id
                         join m in Context.Members.AsNoTracking() on c.MemberId equals m.Id
                         join u in Context.Users.AsNoTracking() on m.UserId equals u.Id
                         join p in Context.Packages.AsNoTracking() on mp.PackageId equals p.Id
                         join su in Context.Users.AsNoTracking() on c.SalesEmployeeId equals su.Id into salesUsers
                         from salesUser in salesUsers.DefaultIfEmpty()
                         select new
                         {
                             c,
                             mp,
                             m.MemberCode,
                             MemberName = u.FullName,
                             MemberPhone = u.PhoneNumber,
                             PackageName = p.Name,
                             PackageTotalSessions = p.TotalSessions,
                             SalesEmployeeName = salesUser != null ? salesUser.FullName : null
                         }).FirstOrDefaultAsync(cancellationToken);

        if (row == null) return null;

        var invoices = await MemberPackageRepository.GetTicketInvoicesAsync(Context, row.c.InvoiceId, cancellationToken);

        return new CancellationTicketDetailDto
        {
            Id = row.c.Id,
            TicketCode = row.c.TicketCode,
            MemberPackageId = row.c.MemberPackageId,
            ContractNumber = row.mp.ContractNumber,
            MemberId = row.c.MemberId,
            MemberCode = row.MemberCode,
            MemberName = row.MemberName,
            MemberPhone = row.MemberPhone,
            PackageName = row.PackageName,
            CancelDate = row.c.CancelDate.ToString("yyyy-MM-dd"),
            TotalPaidSnapshot = row.c.TotalPaidSnapshot,
            UsedValueSnapshot = row.c.UsedValueSnapshot,
            CancelFee = row.c.CancelFee,
            NetCollectableFee = row.c.NetCollectableFee,
            PaidAmount = row.c.PaidAmount,
            PaymentMethod = row.c.PaymentMethod,
            InvoiceId = row.c.InvoiceId,
            RefundAmount = row.c.RefundAmount,
            RefundDate = row.c.RefundDate?.ToString("yyyy-MM-dd"),
            RefundPaymentMethod = row.c.RefundPaymentMethod,
            ExpenseId = row.c.ExpenseId,
            Reason = row.c.Reason,
            Note = row.c.Note,
            PreviousPackageStatus = row.c.PreviousPackageStatus,
            Status = row.c.Status,
            SalesEmployeeId = row.c.SalesEmployeeId,
            SalesEmployeeName = row.SalesEmployeeName,
            CreatedByName = row.c.CreatedByName,
            CreatedDate = row.c.CreatedDate,
            RevokedAt = row.c.RevokedAt,
            RevokedByName = row.c.RevokedByName,
            RevokeReason = row.c.RevokeReason,
            ContractImpact = new TicketContractImpactDto
            {
                PackageName = row.PackageName,
                ContractNumber = row.mp.ContractNumber,
                PreviousStartDate = row.mp.StartDate.ToString("yyyy-MM-dd"),
                NewStartDate = row.mp.StartDate.ToString("yyyy-MM-dd"),
                PreviousEndDate = row.mp.EndDate.ToString("yyyy-MM-dd"),
                NewEndDate = row.mp.EndDate.ToString("yyyy-MM-dd"),
                PreviousTotalSessions = row.mp.TotalSessions ?? row.PackageTotalSessions,
                NewTotalSessions = row.mp.TotalSessions ?? row.PackageTotalSessions,
                PreviousTotalAmount = row.mp.PriceAtPurchase + row.mp.VatAmount,
                NewTotalAmount = row.mp.PriceAtPurchase + row.mp.VatAmount,
                PreviousRemainingDebt = Math.Max(0m, row.mp.PriceAtPurchase + row.mp.VatAmount - row.c.TotalPaidSnapshot),
                NewRemainingDebt = row.c.Status == GymX.Domain.Constants.Contracts.CancellationTicketStatus.Active
                    ? 0m
                    : Math.Max(0m, row.mp.PriceAtPurchase + row.mp.VatAmount - row.c.TotalPaidSnapshot),
                PreviousStatus = row.c.PreviousPackageStatus,
                NewStatus = row.mp.Status
            },
            Invoices = invoices
        };
    }


    public async Task<string> GenerateNextCancellationTicketCodeAsync(DateOnly date, CancellationToken cancellationToken = default)
    {
        var prefix = $"HUY-{date:yyyyMMdd}-";
        var existingCodes = await Context.MemberPackageCancellationHistories
            .AsNoTracking()
            .Where(t => t.TicketCode.StartsWith(prefix))
            .Select(t => t.TicketCode)
            .ToListAsync(cancellationToken);

        return MemberPackageRepository.BuildNextSequentialCode(prefix, existingCodes);
    }

    public Task<bool> HasPendingByPackageIdAsync(Guid memberPackageId, CancellationToken cancellationToken = default)
    {
        return Context.MemberPackageCancellationHistories
            .AsNoTracking()
            .AnyAsync(
                c => c.MemberPackageId == memberPackageId &&
                     c.Status == GymX.Domain.Constants.Contracts.CancellationTicketStatus.PendingPayment,
                cancellationToken);
    }

    public Task<List<MemberPackageCancellationHistory>> GetPendingByInvoiceIdAsync(
        Guid invoiceId,
        CancellationToken cancellationToken = default)
    {
        return Context.MemberPackageCancellationHistories
            .Where(c => c.InvoiceId == invoiceId &&
                        c.Status == GymX.Domain.Constants.Contracts.CancellationTicketStatus.PendingPayment)
            .ToListAsync(cancellationToken);
    }

}