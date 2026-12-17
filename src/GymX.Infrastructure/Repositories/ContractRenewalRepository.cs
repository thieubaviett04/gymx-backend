using GymX.Application.Common.Interfaces.Repositories;
using GymX.Application.Modules.ContractRenewals.DTOs.Response;
using GymX.Application.Modules.Contracts.DTOs.Response;
using GymX.Domain.Common.Models;
using GymX.Domain.Constants;
using GymX.Domain.Constants.Contracts;
using GymX.Domain.Entities.Members;
using GymX.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace GymX.Infrastructure.Repositories;

public sealed class ContractRenewalRepository(ApplicationDbContext context)
    : GenericRepository<MemberPackageRenewalHistory>(context), IContractRenewalRepository
{
    public async Task<PagedResult<RenewalTicketSummaryDto>> GetRenewalTicketsPagedAsync(
        string? search,
        string? status,
        DateOnly? fromDate,
        DateOnly? toDate,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        var query = from r in Context.MemberPackageRenewalHistories.AsNoTracking()
                    join mp in Context.MemberPackages.AsNoTracking() on r.MemberPackageId equals mp.Id
                    join m in Context.Members.AsNoTracking() on r.MemberId equals m.Id
                    join u in Context.Users.AsNoTracking() on m.UserId equals u.Id
                    join p in Context.Packages.AsNoTracking() on mp.PackageId equals p.Id
                    select new
                    {
                        r.Id,
                        r.TicketCode,
                        r.MemberPackageId,
                        mp.ContractNumber,
                        r.MemberId,
                        m.MemberCode,
                        MemberName = u.FullName,
                        MemberPhone = u.PhoneNumber,
                        PackageName = p.Name,
                        r.RenewalNumber,
                        r.RenewalType,
                        r.ExtensionDate,
                        r.AddedMonths,
                        r.AddedDays,
                        r.AddedSessions,
                        r.PreviousEndDate,
                        r.NewEndDate,
                        r.TotalAmount,
                        r.PaidAmount,
                        r.Status,
                        r.CreatedByName,
                        r.CreatedDate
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
            query = query.Where(x => x.ExtensionDate >= fromDate.Value);
        if (toDate.HasValue)
            query = query.Where(x => x.ExtensionDate <= toDate.Value);

        var totalCount = await query.CountAsync(cancellationToken);
        var rows = await query
            .OrderByDescending(x => x.CreatedDate)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        var items = rows.Select(x => new RenewalTicketSummaryDto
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
            RenewalNumber = x.RenewalNumber,
            RenewalType = x.RenewalType,
            ExtensionDate = x.ExtensionDate.ToString("yyyy-MM-dd"),
            AddedMonths = x.AddedMonths,
            AddedDays = x.AddedDays,
            AddedSessions = x.AddedSessions,
            PreviousEndDate = x.PreviousEndDate.ToString("yyyy-MM-dd"),
            NewEndDate = x.NewEndDate.ToString("yyyy-MM-dd"),
            TotalAmount = x.TotalAmount,
            PaidAmount = x.PaidAmount,
            RemainingDebt = Math.Max(0, x.TotalAmount - x.PaidAmount),
            Status = x.Status,
            CreatedByName = x.CreatedByName,
            CreatedDate = x.CreatedDate
        }).ToList();

        return new PagedResult<RenewalTicketSummaryDto>(items, totalCount, page, pageSize);
    }

    public async Task<RenewalTicketDetailDto?> GetRenewalTicketDetailAsync(Guid ticketId, CancellationToken cancellationToken = default)
    {
        var row = await (from r in Context.MemberPackageRenewalHistories.AsNoTracking()
                         where r.Id == ticketId
                         join mp in Context.MemberPackages.AsNoTracking() on r.MemberPackageId equals mp.Id
                         join m in Context.Members.AsNoTracking() on r.MemberId equals m.Id
                         join u in Context.Users.AsNoTracking() on m.UserId equals u.Id
                         join p in Context.Packages.AsNoTracking() on mp.PackageId equals p.Id
                         join su in Context.Users.AsNoTracking() on r.SalesEmployeeId equals su.Id into salesUsers
                         from salesUser in salesUsers.DefaultIfEmpty()
                         select new
                         {
                             r,
                             mp,
                             m.MemberCode,
                             MemberName = u.FullName,
                             MemberPhone = u.PhoneNumber,
                             PackageName = p.Name,
                             PackageTotalSessions = p.TotalSessions,
                             SalesEmployeeName = salesUser != null ? salesUser.FullName : null
                         }).FirstOrDefaultAsync(cancellationToken);

        if (row == null) return null;

        var invoices = await MemberPackageRepository.GetTicketInvoicesAsync(Context, row.r.InvoiceId, cancellationToken);
        var contractPaid = await MemberPackageRepository.GetContractPaidAmountAsync(Context, row.mp.Id, cancellationToken);
        var currentTotal = row.mp.PriceAtPurchase + row.mp.VatAmount;
        var isActive = string.Equals(row.r.Status, GymX.Domain.Constants.Contracts.RenewalTicketStatus.Active, StringComparison.OrdinalIgnoreCase);
        var prevTotal = isActive ? Math.Max(0m, currentTotal - row.r.TotalAmount) : currentTotal;
        var newTotal = isActive ? currentTotal : currentTotal + row.r.TotalAmount;
        var paidBefore = isActive ? Math.Max(0m, contractPaid - row.r.PaidAmount) : contractPaid;
        var effectiveRenewalTotalSessions = row.mp.TotalSessions ?? row.PackageTotalSessions;

        return new RenewalTicketDetailDto
        {
            Id = row.r.Id,
            TicketCode = row.r.TicketCode,
            MemberPackageId = row.r.MemberPackageId,
            ContractNumber = row.mp.ContractNumber,
            MemberId = row.r.MemberId,
            MemberCode = row.MemberCode,
            MemberName = row.MemberName,
            MemberPhone = row.MemberPhone,
            PackageName = row.PackageName,
            RenewalNumber = row.r.RenewalNumber,
            RenewalType = row.r.RenewalType,
            ExtensionDate = row.r.ExtensionDate.ToString("yyyy-MM-dd"),
            AddedMonths = row.r.AddedMonths,
            AddedDays = row.r.AddedDays,
            AddedSessions = row.r.AddedSessions,
            PreviousStartDate = row.r.PreviousStartDate.ToString("yyyy-MM-dd"),
            NewStartDate = row.r.NewStartDate.ToString("yyyy-MM-dd"),
            PreviousEndDate = row.r.PreviousEndDate.ToString("yyyy-MM-dd"),
            NewEndDate = row.r.NewEndDate.ToString("yyyy-MM-dd"),
            BasePrice = row.r.BasePrice,
            DiscountPercent = row.r.DiscountPercent,
            DiscountAmount = row.r.DiscountAmount,
            ApplyVat = row.r.ApplyVat,
            VatPercent = row.r.VatPercent,
            VatAmount = row.r.VatAmount,
            PriceIncludesVat = row.r.PriceIncludesVat,
            TotalAmount = row.r.TotalAmount,
            PaidAmount = row.r.PaidAmount,
            RemainingDebt = Math.Max(0, row.r.TotalAmount - row.r.PaidAmount),
            PaymentMethod = row.r.PaymentMethod,
            InvoiceId = row.r.InvoiceId,
            SalesEmployeeId = row.r.SalesEmployeeId,
            SalesEmployeeName = row.SalesEmployeeName,
            Note = row.r.Note,
            Status = row.r.Status,
            CreatedByName = row.r.CreatedByName,
            CreatedDate = row.r.CreatedDate,
            CancelledAt = row.r.CancelledAt,
            CancelReason = row.r.CancelReason,
            CancelledByName = row.r.CancelledByName,
            ContractImpact = new TicketContractImpactDto
            {
                PackageName = row.PackageName,
                ContractNumber = row.mp.ContractNumber,
                PreviousStartDate = row.r.PreviousStartDate.ToString("yyyy-MM-dd"),
                NewStartDate = row.r.NewStartDate.ToString("yyyy-MM-dd"),
                PreviousEndDate = row.r.PreviousEndDate.ToString("yyyy-MM-dd"),
                NewEndDate = row.r.NewEndDate.ToString("yyyy-MM-dd"),
                PreviousTotalSessions = effectiveRenewalTotalSessions.HasValue ? Math.Max(0, effectiveRenewalTotalSessions.Value - (isActive ? row.r.AddedSessions : 0)) : null,
                NewTotalSessions = effectiveRenewalTotalSessions.HasValue ? (isActive ? effectiveRenewalTotalSessions : effectiveRenewalTotalSessions.Value + row.r.AddedSessions) : null,
                PreviousTotalAmount = prevTotal,
                NewTotalAmount = newTotal,
                PreviousRemainingDebt = Math.Max(0m, prevTotal - paidBefore),
                NewRemainingDebt = Math.Max(0m, newTotal - contractPaid),
                PreviousStatus = row.r.PreviousPackageStatus,
                NewStatus = row.mp.Status
            },
            Invoices = invoices
        };
    }


    public async Task<string> GenerateNextRenewalTicketCodeAsync(DateOnly date, CancellationToken cancellationToken = default)
    {
        var prefix = $"GH-{date:yyyyMMdd}-";
        var existingCodes = await Context.MemberPackageRenewalHistories
            .AsNoTracking()
            .Where(t => t.TicketCode.StartsWith(prefix))
            .Select(t => t.TicketCode)
            .ToListAsync(cancellationToken);

        return MemberPackageRepository.BuildNextSequentialCode(prefix, existingCodes);
    }


    public Task<List<MemberPackageRenewalHistory>> GetPendingByPackageIdAsync(
        Guid memberPackageId,
        CancellationToken cancellationToken = default)
    {
        return Context.MemberPackageRenewalHistories
            .Where(r => r.MemberPackageId == memberPackageId &&
                        (r.Status == GymX.Domain.Constants.Contracts.RenewalTicketStatus.PendingSignature ||
                         r.Status == GymX.Domain.Constants.Contracts.RenewalTicketStatus.PendingPayment))
            .ToListAsync(cancellationToken);
    }

    public Task<List<MemberPackageRenewalHistory>> GetPendingByInvoiceIdAsync(
        Guid invoiceId,
        CancellationToken cancellationToken = default)
    {
        return Context.MemberPackageRenewalHistories
            .Where(r => r.InvoiceId == invoiceId &&
                        r.Status == GymX.Domain.Constants.Contracts.RenewalTicketStatus.PendingPayment)
            .ToListAsync(cancellationToken);
    }

    public Task<int> CountByPackageIdAsync(
        Guid memberPackageId,
        CancellationToken cancellationToken = default)
    {
        return Context.MemberPackageRenewalHistories
            .CountAsync(r => r.MemberPackageId == memberPackageId, cancellationToken);
    }

}