using GymX.Application.Common.Interfaces.Repositories;
using GymX.Application.Modules.Contracts.DTOs.Response;
using GymX.Application.Modules.ContractTransfers.DTOs.Response;
using GymX.Domain.Common.Models;
using GymX.Domain.Constants;
using GymX.Domain.Constants.Contracts;
using GymX.Domain.Entities.Members;
using GymX.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace GymX.Infrastructure.Repositories;

public sealed class ContractTransferRepository(ApplicationDbContext context)
    : GenericRepository<MemberPackageTransferHistory>(context), IContractTransferRepository
{
    public async Task<PagedResult<TransferTicketSummaryDto>> GetTransferTicketsPagedAsync(
        string? search,
        string? status,
        DateOnly? fromDate,
        DateOnly? toDate,
        int page,
        int pageSize,
        Guid? memberPackageId = null,
        CancellationToken cancellationToken = default)
    {
        var query = from t in Context.MemberPackageTransferHistories.AsNoTracking()
                    join smp in Context.MemberPackages.AsNoTracking() on t.SourceMemberPackageId equals smp.Id
                    join p in Context.Packages.AsNoTracking() on smp.PackageId equals p.Id
                    join sm in Context.Members.AsNoTracking() on t.SourceMemberId equals sm.Id
                    join su in Context.Users.AsNoTracking() on sm.UserId equals su.Id
                    join tm in Context.Members.AsNoTracking() on t.TargetMemberId equals tm.Id
                    join tu in Context.Users.AsNoTracking() on tm.UserId equals tu.Id
                    select new
                    {
                        t.Id,
                        t.TicketCode,
                        t.SourceMemberPackageId,
                        t.TargetMemberPackageId,
                        t.SequentialPackageId,
                        SourceContractNumber = smp.ContractNumber,
                        t.NewContractNumber,
                        t.SourceMemberId,
                        SourceMemberCode = sm.MemberCode,
                        SourceMemberName = su.FullName,
                        SourceMemberPhone = su.PhoneNumber,
                        t.TargetMemberId,
                        TargetMemberCode = tm.MemberCode,
                        TargetMemberName = tu.FullName,
                        TargetMemberPhone = tu.PhoneNumber,
                        PackageName = p.Name,
                        t.TransferDate,
                        t.RemainingDays,
                        t.RemainingSessions,
                        t.TransferredDebtAmount,
                        t.TotalAmount,
                        t.PaidAmount,
                        t.FeePayer,
                        t.Status,
                        t.CreatedByName,
                        t.CreatedDate
                    };

        if (!string.IsNullOrWhiteSpace(search))
        {
            var pattern = $"%{search.Trim()}%";
            query = query.Where(x =>
                EF.Functions.ILike(x.TicketCode, pattern) ||
                (x.SourceContractNumber != null && EF.Functions.ILike(x.SourceContractNumber, pattern)) ||
                (x.NewContractNumber != null && EF.Functions.ILike(x.NewContractNumber, pattern)) ||
                EF.Functions.ILike(x.SourceMemberName, pattern) ||
                EF.Functions.ILike(x.TargetMemberName, pattern) ||
                EF.Functions.ILike(x.SourceMemberCode, pattern) ||
                EF.Functions.ILike(x.TargetMemberCode, pattern));
        }

        if (!string.IsNullOrWhiteSpace(status))
        {
            var normalized = status.Trim().ToUpperInvariant();
            if (normalized == TransferTicketStatus.Approved)
            {
                query = query.Where(x =>
                    x.Status == TransferTicketStatus.Approved ||
                    x.Status == TransferTicketStatus.AutoApproved);
            }
            else
            {
                query = query.Where(x => x.Status == normalized);
            }
        }

        if (memberPackageId.HasValue)
        {
            var pkgId = memberPackageId.Value;
            query = query.Where(x =>
                x.SourceMemberPackageId == pkgId ||
                x.TargetMemberPackageId == pkgId ||
                x.SequentialPackageId == pkgId);
        }

        if (fromDate.HasValue)
            query = query.Where(x => x.TransferDate >= fromDate.Value);
        if (toDate.HasValue)
            query = query.Where(x => x.TransferDate <= toDate.Value);

        var totalCount = await query.CountAsync(cancellationToken);
        var rows = await query
            .OrderByDescending(x => x.CreatedDate)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        var items = rows.Select(x => new TransferTicketSummaryDto
        {
            Id = x.Id,
            TicketCode = x.TicketCode,
            SourceMemberPackageId = x.SourceMemberPackageId,
            TargetMemberPackageId = x.TargetMemberPackageId,
            SourceContractNumber = x.SourceContractNumber,
            NewContractNumber = x.NewContractNumber,
            SourceMemberId = x.SourceMemberId,
            SourceMemberCode = x.SourceMemberCode,
            SourceMemberName = x.SourceMemberName,
            SourceMemberPhone = x.SourceMemberPhone,
            TargetMemberId = x.TargetMemberId,
            TargetMemberCode = x.TargetMemberCode,
            TargetMemberName = x.TargetMemberName,
            TargetMemberPhone = x.TargetMemberPhone,
            PackageName = x.PackageName,
            TransferDate = x.TransferDate.ToString("yyyy-MM-dd"),
            RemainingDays = x.RemainingDays,
            RemainingSessions = x.RemainingSessions,
            TransferredDebtAmount = x.TransferredDebtAmount,
            TotalAmount = x.TotalAmount,
            PaidAmount = x.PaidAmount,
            RemainingDebt = Math.Max(0m, x.TotalAmount - x.PaidAmount),
            FeePayer = x.FeePayer,
            Status = NormalizeStatus(x.Status),
            CreatedByName = x.CreatedByName,
            CreatedDate = x.CreatedDate
        }).ToList();

        return new PagedResult<TransferTicketSummaryDto>(items, totalCount, page, pageSize);
    }

    public async Task<TransferTicketDetailDto?> GetTransferTicketDetailAsync(Guid ticketId, CancellationToken cancellationToken = default)
    {
        var row = await (from t in Context.MemberPackageTransferHistories.AsNoTracking()
                         where t.Id == ticketId
                         join smp in Context.MemberPackages.AsNoTracking() on t.SourceMemberPackageId equals smp.Id
                         join p in Context.Packages.AsNoTracking() on smp.PackageId equals p.Id
                         join sm in Context.Members.AsNoTracking() on t.SourceMemberId equals sm.Id
                         join su in Context.Users.AsNoTracking() on sm.UserId equals su.Id
                         join tm in Context.Members.AsNoTracking() on t.TargetMemberId equals tm.Id
                         join tu in Context.Users.AsNoTracking() on tm.UserId equals tu.Id
                         join suser in Context.Users.AsNoTracking() on t.SalesEmployeeId equals suser.Id into salesUsers
                         from salesUser in salesUsers.DefaultIfEmpty()
                         select new
                         {
                             t,
                             smp,
                             PackageName = p.Name,
                             PackageTotalSessions = p.TotalSessions,
                             SourceMemberCode = sm.MemberCode,
                             SourceMemberName = su.FullName,
                             SourceMemberPhone = su.PhoneNumber,
                             TargetMemberCode = tm.MemberCode,
                             TargetMemberName = tu.FullName,
                             TargetMemberPhone = tu.PhoneNumber,
                             SalesEmployeeName = salesUser != null ? salesUser.FullName : null
                         }).FirstOrDefaultAsync(cancellationToken);

        if (row == null) return null;

        var invoices = await MemberPackageRepository.GetTicketInvoicesAsync(Context, row.t.InvoiceId, cancellationToken);

        return new TransferTicketDetailDto
        {
            Id = row.t.Id,
            TicketCode = row.t.TicketCode,
            SourceMemberPackageId = row.t.SourceMemberPackageId,
            TargetMemberPackageId = row.t.TargetMemberPackageId,
            SequentialPackageId = row.t.SequentialPackageId,
            SourceContractNumber = row.smp.ContractNumber,
            NewContractNumber = row.t.NewContractNumber,
            SourceMemberId = row.t.SourceMemberId,
            SourceMemberCode = row.SourceMemberCode,
            SourceMemberName = row.SourceMemberName,
            SourceMemberPhone = row.SourceMemberPhone,
            TargetMemberId = row.t.TargetMemberId,
            TargetMemberCode = row.TargetMemberCode,
            TargetMemberName = row.TargetMemberName,
            TargetMemberPhone = row.TargetMemberPhone,
            PackageName = row.PackageName,
            TransferDate = row.t.TransferDate.ToString("yyyy-MM-dd"),
            RemainingDays = row.t.RemainingDays,
            RemainingSessions = row.t.RemainingSessions,
            SourcePaidSnapshot = row.t.SourcePaidSnapshot,
            UsedValueSnapshot = row.t.UsedValueSnapshot,
            RemainingValueSnapshot = row.t.RemainingValueSnapshot,
            TransferredDebtAmount = row.t.TransferredDebtAmount,
            NewStartDate = row.t.NewStartDate.ToString("yyyy-MM-dd"),
            NewEndDate = row.t.NewEndDate.ToString("yyyy-MM-dd"),
            TransferFee = row.t.TransferFee,
            TrainerUpgradeFee = row.t.TrainerUpgradeFee,
            FeePayer = row.t.FeePayer,
            ApplyVat = row.t.ApplyVat,
            VatPercent = row.t.VatPercent,
            VatAmount = row.t.VatAmount,
            PriceIncludesVat = row.t.PriceIncludesVat,
            TotalAmount = row.t.TotalAmount,
            PaidAmount = row.t.PaidAmount,
            RemainingDebt = Math.Max(0m, row.t.TotalAmount - row.t.PaidAmount),
            PaymentMethod = row.t.PaymentMethod,
            InvoiceId = row.t.InvoiceId,
            SalesEmployeeId = row.t.SalesEmployeeId,
            SalesEmployeeName = row.SalesEmployeeName,
            ActivateImmediately = row.t.ActivateImmediately,
            Status = NormalizeStatus(row.t.Status),
            CreatedByName = row.t.CreatedByName,
            CreatedDate = row.t.CreatedDate,
            CancelledAt = row.t.CancelledAt,
            CancelReason = row.t.CancelReason,
            CancelledByName = row.t.CancelledByName,
            ContractImpact = new TicketContractImpactDto
            {
                PackageName = row.PackageName,
                ContractNumber = row.t.NewContractNumber ?? row.smp.ContractNumber,
                PreviousStartDate = row.smp.StartDate.ToString("yyyy-MM-dd"),
                NewStartDate = row.t.NewStartDate.ToString("yyyy-MM-dd"),
                PreviousEndDate = row.smp.EndDate.ToString("yyyy-MM-dd"),
                NewEndDate = row.t.NewEndDate.ToString("yyyy-MM-dd"),
                PreviousTotalSessions = row.smp.TotalSessions ?? row.PackageTotalSessions,
                NewTotalSessions = row.smp.TotalSessions ?? row.PackageTotalSessions,
                PreviousTotalAmount = row.smp.PriceAtPurchase + row.smp.VatAmount,
                NewTotalAmount = row.smp.PriceAtPurchase + row.smp.VatAmount,
                PreviousRemainingDebt = Math.Max(0m, row.smp.PriceAtPurchase + row.smp.VatAmount - row.t.SourcePaidSnapshot),
                NewRemainingDebt = row.t.TransferredDebtAmount,
                PreviousStatus = MemberPackageStatus.Active,
                NewStatus = row.smp.Status
            },
            Invoices = invoices
        };
    }


    public async Task<string> GenerateNextTransferTicketCodeAsync(DateOnly date, CancellationToken cancellationToken = default)
    {
        var prefix = $"CN-{date:yyyyMMdd}-";
        var existingCodes = await Context.MemberPackageTransferHistories
            .AsNoTracking()
            .Where(t => t.TicketCode.StartsWith(prefix))
            .Select(t => t.TicketCode)
            .ToListAsync(cancellationToken);

        return MemberPackageRepository.BuildNextSequentialCode(prefix, existingCodes);
    }


    public Task<List<MemberPackageTransferHistory>> GetPendingBySourcePackageIdAsync(
        Guid sourceMemberPackageId,
        CancellationToken cancellationToken = default)
    {
        return Context.MemberPackageTransferHistories
            .Where(t => t.SourceMemberPackageId == sourceMemberPackageId &&
                        (t.Status == GymX.Domain.Constants.Contracts.TransferTicketStatus.PendingSignature ||
                         t.Status == GymX.Domain.Constants.Contracts.TransferTicketStatus.PendingPayment))
            .ToListAsync(cancellationToken);
    }

    public Task<List<MemberPackageTransferHistory>> GetPendingByInvoiceIdAsync(
        Guid invoiceId,
        CancellationToken cancellationToken = default)
    {
        return Context.MemberPackageTransferHistories
            .Where(t => t.InvoiceId == invoiceId &&
                        t.Status == GymX.Domain.Constants.Contracts.TransferTicketStatus.PendingPayment)
            .ToListAsync(cancellationToken);
    }

    private static string NormalizeStatus(string status)
        => string.Equals(status, TransferTicketStatus.AutoApproved, StringComparison.OrdinalIgnoreCase)
            ? TransferTicketStatus.Approved
            : status;
}