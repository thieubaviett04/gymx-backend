using GymX.Application.Common.Interfaces.Repositories;
using GymX.Application.Modules.ContractFreezes.DTOs.Response;
using GymX.Application.Modules.Contracts.DTOs.Response;
using GymX.Domain.Common.Models;
using GymX.Domain.Constants;
using GymX.Domain.Constants.Contracts;
using GymX.Domain.Entities.Members;
using GymX.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace GymX.Infrastructure.Repositories;

public sealed class ContractFreezeRepository(ApplicationDbContext context)
    : GenericRepository<MemberPackageFreezeHistory>(context), IContractFreezeRepository
{
    public async Task<PagedResult<FreezeTicketSummaryDto>> GetFreezeTicketsPagedAsync(
        string? search,
        string? status,
        DateOnly? fromDate,
        DateOnly? toDate,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        var query = from f in Context.MemberPackageFreezeHistories.AsNoTracking()
                    where f.Status != GymX.Domain.Constants.Contracts.FreezeTicketStatus.Deleted
                    join mp in Context.MemberPackages.AsNoTracking() on f.MemberPackageId equals mp.Id
                    join m in Context.Members.AsNoTracking() on f.MemberId equals m.Id
                    join u in Context.Users.AsNoTracking() on m.UserId equals u.Id
                    join p in Context.Packages.AsNoTracking() on mp.PackageId equals p.Id
                    select new
                    {
                        f.Id,
                        f.TicketCode,
                        f.MemberPackageId,
                        mp.ContractNumber,
                        f.MemberId,
                        m.MemberCode,
                        MemberName = u.FullName,
                        MemberPhone = u.PhoneNumber,
                        PackageName = p.Name,
                        f.FreezeNumber,
                        f.FreezeStartDate,
                        f.ResumeDate,
                        f.ActualResumeDate,
                        f.FreezeMonths,
                        f.FreezeDays,
                        f.AddedExtensionDays,
                        f.TotalAmount,
                        f.PaidAmount,
                        f.Status,
                        f.Reason,
                        f.CreatedByName,
                        f.CreatedDate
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
            query = query.Where(x => x.FreezeStartDate >= fromDate.Value);
        if (toDate.HasValue)
            query = query.Where(x => x.FreezeStartDate <= toDate.Value);

        var totalCount = await query.CountAsync(cancellationToken);
        var rows = await query
            .OrderByDescending(x => x.CreatedDate)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        var items = rows.Select(x => new FreezeTicketSummaryDto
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
            FreezeNumber = x.FreezeNumber,
            FreezeStartDate = x.FreezeStartDate.ToString("yyyy-MM-dd"),
            ResumeDate = x.ResumeDate.ToString("yyyy-MM-dd"),
            ActualResumeDate = x.ActualResumeDate?.ToString("yyyy-MM-dd"),
            FreezeMonths = x.FreezeMonths,
            FreezeDays = x.FreezeDays,
            AddedExtensionDays = x.AddedExtensionDays,
            TotalAmount = x.TotalAmount,
            PaidAmount = x.PaidAmount,
            RemainingDebt = Math.Max(0m, x.TotalAmount - x.PaidAmount),
            Status = x.Status,
            Reason = x.Reason,
            CreatedByName = x.CreatedByName,
            CreatedDate = x.CreatedDate
        }).ToList();

        return new PagedResult<FreezeTicketSummaryDto>(items, totalCount, page, pageSize);
    }

    public async Task<FreezeTicketDetailDto?> GetFreezeTicketDetailAsync(Guid ticketId, CancellationToken cancellationToken = default)
    {
        var row = await (from f in Context.MemberPackageFreezeHistories.AsNoTracking()
                         where f.Id == ticketId && f.Status != GymX.Domain.Constants.Contracts.FreezeTicketStatus.Deleted
                         join mp in Context.MemberPackages.AsNoTracking() on f.MemberPackageId equals mp.Id
                         join m in Context.Members.AsNoTracking() on f.MemberId equals m.Id
                         join u in Context.Users.AsNoTracking() on m.UserId equals u.Id
                         join p in Context.Packages.AsNoTracking() on mp.PackageId equals p.Id
                         join su in Context.Users.AsNoTracking() on f.SalesEmployeeId equals su.Id into salesUsers
                         from salesUser in salesUsers.DefaultIfEmpty()
                         select new
                         {
                             f,
                             mp,
                             m.MemberCode,
                             MemberName = u.FullName,
                             MemberPhone = u.PhoneNumber,
                             PackageName = p.Name,
                             PackageTotalSessions = p.TotalSessions,
                             SalesEmployeeName = salesUser != null ? salesUser.FullName : null
                         }).FirstOrDefaultAsync(cancellationToken);

        if (row == null) return null;

        var invoices = await MemberPackageRepository.GetTicketInvoicesAsync(Context, row.f.InvoiceId, cancellationToken);
        var contractPaid = await MemberPackageRepository.GetContractPaidAmountAsync(Context, row.mp.Id, cancellationToken);
        var contractTotal = row.mp.PriceAtPurchase + row.mp.VatAmount;
        var remainingDebt = Math.Max(0m, contractTotal - contractPaid);

        return new FreezeTicketDetailDto
        {
            Id = row.f.Id,
            TicketCode = row.f.TicketCode,
            MemberPackageId = row.f.MemberPackageId,
            ContractNumber = row.mp.ContractNumber,
            MemberId = row.f.MemberId,
            MemberCode = row.MemberCode,
            MemberName = row.MemberName,
            MemberPhone = row.MemberPhone,
            PackageName = row.PackageName,
            FreezeNumber = row.f.FreezeNumber,
            FreezeStartDate = row.f.FreezeStartDate.ToString("yyyy-MM-dd"),
            ResumeDate = row.f.ResumeDate.ToString("yyyy-MM-dd"),
            ActualResumeDate = row.f.ActualResumeDate?.ToString("yyyy-MM-dd"),
            FreezeMonths = row.f.FreezeMonths,
            FreezeDays = row.f.FreezeDays,
            AddedExtensionDays = row.f.AddedExtensionDays,
            FreezeFee = row.f.FreezeFee,
            ApplyVat = row.f.ApplyVat,
            VatPercent = row.f.VatPercent,
            VatAmount = row.f.VatAmount,
            PriceIncludesVat = row.f.PriceIncludesVat,
            TotalAmount = row.f.TotalAmount,
            PaidAmount = row.f.PaidAmount,
            RemainingDebt = Math.Max(0m, row.f.TotalAmount - row.f.PaidAmount),
            PaymentMethod = row.f.PaymentMethod,
            InvoiceId = row.f.InvoiceId,
            SalesEmployeeId = row.f.SalesEmployeeId,
            SalesEmployeeName = row.SalesEmployeeName,
            Reason = row.f.Reason,
            Note = row.f.Note,
            Status = row.f.Status,
            CreatedByName = row.f.CreatedByName,
            CreatedDate = row.f.CreatedDate,
            CancelledAt = row.f.CancelledAt,
            CancelReason = row.f.CancelReason,
            CancelledByName = row.f.CancelledByName,
            ContractImpact = new TicketContractImpactDto
            {
                PackageName = row.PackageName,
                ContractNumber = row.mp.ContractNumber,
                PreviousStartDate = row.mp.StartDate.ToString("yyyy-MM-dd"),
                NewStartDate = row.mp.StartDate.ToString("yyyy-MM-dd"),
                PreviousEndDate = row.mp.EndDate.AddDays(-row.f.AddedExtensionDays).ToString("yyyy-MM-dd"),
                NewEndDate = row.mp.EndDate.ToString("yyyy-MM-dd"),
                PreviousTotalSessions = row.mp.TotalSessions ?? row.PackageTotalSessions,
                NewTotalSessions = row.mp.TotalSessions ?? row.PackageTotalSessions,
                PreviousTotalAmount = contractTotal,
                NewTotalAmount = contractTotal,
                PreviousRemainingDebt = remainingDebt,
                NewRemainingDebt = remainingDebt,
                PreviousStatus = MemberPackageStatus.Active,
                NewStatus = row.mp.Status
            },
            Invoices = invoices
        };
    }


    public async Task<string> GenerateNextFreezeTicketCodeAsync(DateOnly date, CancellationToken cancellationToken = default)
    {
        var prefix = $"BL-{date:yyyyMMdd}-";
        var existingCodes = await Context.MemberPackageFreezeHistories
            .AsNoTracking()
            .Where(t => t.TicketCode.StartsWith(prefix))
            .Select(t => t.TicketCode)
            .ToListAsync(cancellationToken);

        return MemberPackageRepository.BuildNextSequentialCode(prefix, existingCodes);
    }


    public Task<List<MemberPackageFreezeHistory>> GetOpenByPackageIdAsync(
        Guid memberPackageId,
        CancellationToken cancellationToken = default)
    {
        return Context.MemberPackageFreezeHistories
            .Where(f => f.MemberPackageId == memberPackageId &&
                        (f.Status == GymX.Domain.Constants.Contracts.FreezeTicketStatus.Active ||
                         f.Status == GymX.Domain.Constants.Contracts.FreezeTicketStatus.Scheduled ||
                         f.Status == GymX.Domain.Constants.Contracts.FreezeTicketStatus.PendingPayment))
            .ToListAsync(cancellationToken);
    }

    public Task<MemberPackageFreezeHistory?> GetLatestActiveByPackageIdAsync(
        Guid memberPackageId,
        CancellationToken cancellationToken = default)
    {
        return Context.MemberPackageFreezeHistories
            .Where(f => f.MemberPackageId == memberPackageId &&
                        f.Status == GymX.Domain.Constants.Contracts.FreezeTicketStatus.Active)
            .OrderByDescending(f => f.CreatedDate)
            .FirstOrDefaultAsync(cancellationToken);
    }

    public Task<MemberPackageFreezeHistory?> GetLatestAutoCancelledByPackageIdAsync(
        Guid memberPackageId,
        string cancelReason,
        CancellationToken cancellationToken = default)
    {
        return Context.MemberPackageFreezeHistories
            .Where(f => f.MemberPackageId == memberPackageId &&
                        f.Status == GymX.Domain.Constants.Contracts.FreezeTicketStatus.Cancelled &&
                        f.CancelReason == cancelReason)
            .OrderByDescending(f => f.CancelledAt)
            .FirstOrDefaultAsync(cancellationToken);
    }

    public Task<int> CountByPackageIdAsync(
        Guid memberPackageId,
        CancellationToken cancellationToken = default)
    {
        return Context.MemberPackageFreezeHistories
            .CountAsync(f => f.MemberPackageId == memberPackageId, cancellationToken);
    }


    public Task<List<MemberPackageFreezeHistory>> GetPendingOrScheduledByPackageIdAsync(
        Guid memberPackageId,
        CancellationToken cancellationToken = default)
    {
        return DbSet
            .Where(f => f.MemberPackageId == memberPackageId &&
                        (f.Status == FreezeTicketStatus.Scheduled ||
                         f.Status == FreezeTicketStatus.PendingPayment))
            .ToListAsync(cancellationToken);
    }
}