using GymX.Application.Common.Interfaces.Repositories;
using GymX.Application.Modules.ContractCancellations.DTOs.Response;
using GymX.Application.Modules.Contracts.DTOs.Response;
using GymX.Application.Modules.ContractFreezes.DTOs.Response;
using GymX.Application.Modules.ContractRenewals.DTOs.Response;
using GymX.Application.Modules.ContractTransfers.DTOs.Response;
using GymX.Domain.Common.Models;
using GymX.Domain.Constants;
using GymX.Domain.Constants.Finance;
using GymX.Domain.Entities.Members;
using GymX.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace GymX.Infrastructure.Repositories;

public class MemberPackageRepository(ApplicationDbContext context) : GenericRepository<MemberPackage>(context), IMemberPackageRepository
{
    private static int ComputeDaysRemaining(string status, DateOnly startDate, DateOnly endDate, DateOnly? suspendedUntil, DateOnly todayVn)
    {
        if (string.Equals(status, MemberPackageStatus.Cancelled, StringComparison.OrdinalIgnoreCase) ||
            string.Equals(status, MemberPackageStatus.TransferredOut, StringComparison.OrdinalIgnoreCase) ||
            string.Equals(status, MemberPackageStatus.Locked, StringComparison.OrdinalIgnoreCase))
        {
            return 0;
        }

        if (string.Equals(status, MemberPackageStatus.Suspended, StringComparison.OrdinalIgnoreCase) && suspendedUntil.HasValue)
        {
            return Math.Max(0, endDate.DayNumber - suspendedUntil.Value.DayNumber);
        }

        if (startDate > todayVn)
        {
            return Math.Max(0, endDate.DayNumber - startDate.DayNumber);
        }

        return Math.Max(0, endDate.DayNumber - todayVn.DayNumber);
    }
    public Task<MemberPackage?> GetActiveByMemberIdAsync(Guid memberId, CancellationToken cancellationToken = default)
    {
        return DbSet
            .Where(mp => mp.MemberId == memberId && (mp.Status == MemberPackageStatus.Active || mp.Status == MemberPackageStatus.Suspended))
            .OrderByDescending(mp => mp.EndDate)
            .FirstOrDefaultAsync(cancellationToken);
    }

    public Task<List<MemberPackage>> GetActiveEntitiesByMemberIdAsync(Guid memberId, CancellationToken cancellationToken = default)
    {
        return DbSet
            .Where(memberPackage => memberPackage.MemberId == memberId && memberPackage.Status == MemberPackageStatus.Active)
            .OrderByDescending(memberPackage => memberPackage.CreatedDate)
            .ToListAsync(cancellationToken);
    }

    public Task<List<MemberPackage>> GetViolationSuspendedEntitiesByMemberIdAsync(Guid memberId, CancellationToken cancellationToken = default)
    {
        return DbSet
            .Where(memberPackage =>
                memberPackage.MemberId == memberId &&
                memberPackage.Status == MemberPackageStatus.Suspended &&
                memberPackage.SuspendedReason != null &&
                EF.Functions.ILike(memberPackage.SuspendedReason, $"{MemberViolationPolicy.ViolationSuspendReasonPrefix}%"))
            .OrderByDescending(memberPackage => memberPackage.CreatedDate)
            .ToListAsync(cancellationToken);
    }

    public Task<List<MemberPackage>> GetAllNonTerminalByMemberIdAsync(Guid memberId, CancellationToken cancellationToken = default)
    {
        return DbSet
            .Where(memberPackage => memberPackage.MemberId == memberId &&
                (memberPackage.Status == MemberPackageStatus.Active ||
                 memberPackage.Status == MemberPackageStatus.Pending ||
                 memberPackage.Status == MemberPackageStatus.PendingSignature ||
                 memberPackage.Status == MemberPackageStatus.PendingPayment ||
                 memberPackage.Status == MemberPackageStatus.Suspended))
            .OrderByDescending(memberPackage => memberPackage.CreatedDate)
            .ToListAsync(cancellationToken);
    }

    public Task<List<MemberPackageDetailDto>> GetPackagesByMemberIdAsync(Guid memberId, CancellationToken cancellationToken = default)
    {
        return ProjectMemberPackageDetailsAsync(
            DbSet.AsNoTracking().Where(mp => mp.MemberId == memberId).OrderByDescending(mp => mp.CreatedDate),
            cancellationToken);
    }

    public async Task<MemberPackageDetailDto?> GetMemberPackageDetailDtoAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var items = await ProjectMemberPackageDetailsAsync(
            DbSet.AsNoTracking().Where(mp => mp.Id == id),
            cancellationToken);
        return items.FirstOrDefault();
    }

    public async Task<List<SequentialPackageOptionDto>> GetSequentialPackageOptionsAsync(
        Guid targetMemberId,
        Guid packageId,
        DateOnly todayVn,
        Guid? effectiveTrainerId,
        bool isPtPackage,
        CancellationToken cancellationToken = default)
    {
        var rows = await (
            from mp in DbSet.AsNoTracking()
            where mp.MemberId == targetMemberId &&
                  mp.PackageId == packageId &&
                  mp.EndDate >= todayVn &&
                  (mp.Status == MemberPackageStatus.Active ||
                   mp.Status == MemberPackageStatus.Suspended ||
                   mp.Status == MemberPackageStatus.Pending)
            join p in Context.Packages.AsNoTracking() on mp.PackageId equals p.Id
            join tr in Context.Trainers.AsNoTracking() on mp.TrainerId equals tr.Id into trainers
            from trainer in trainers.DefaultIfEmpty()
            join te in Context.Employees.AsNoTracking() on trainer.EmployeeId equals te.Id into trainerEmployees
            from trainerEmp in trainerEmployees.DefaultIfEmpty()
            join tuser in Context.Users.AsNoTracking() on trainerEmp.UserId equals tuser.Id into trainerUsers
            from trainerUser in trainerUsers.DefaultIfEmpty()
            orderby mp.EndDate descending
            select new
            {
                mp.Id,
                mp.ContractNumber,
                PackageName = p.Name,
                mp.EndDate,
                mp.Status,
                mp.TrainerId,
                TrainerName = trainerUser != null ? trainerUser.FullName : null
            }).ToListAsync(cancellationToken);

        return rows.Select(x => new SequentialPackageOptionDto
        {
            MemberPackageId = x.Id,
            ContractNumber = x.ContractNumber,
            PackageName = x.PackageName,
            EndDate = x.EndDate.ToString("yyyy-MM-dd"),
            Status = x.Status,
            TrainerId = x.TrainerId,
            TrainerName = x.TrainerName,
            MatchesTrainer = !isPtPackage || (x.TrainerId.HasValue && effectiveTrainerId.HasValue && x.TrainerId == effectiveTrainerId)
        }).ToList();
    }

    private async Task<List<MemberPackageDetailDto>> ProjectMemberPackageDetailsAsync(
        IQueryable<MemberPackage> source,
        CancellationToken cancellationToken)
    {
        var rows = await (from mp in source
                          join p in Context.Packages.AsNoTracking() on mp.PackageId equals p.Id
                          join targetMember in Context.Members.AsNoTracking() on mp.TransferredToMemberId equals targetMember.Id into targetMembers
                          from tm in targetMembers.DefaultIfEmpty()
                          join targetUser in Context.Users.AsNoTracking() on tm.UserId equals targetUser.Id into targetUsers
                          from tu in targetUsers.DefaultIfEmpty()
                          join tr in Context.Trainers.AsNoTracking() on mp.TrainerId equals tr.Id into trainers
                          from trainer in trainers.DefaultIfEmpty()
                          join te in Context.Employees.AsNoTracking() on trainer.EmployeeId equals te.Id into trainerEmployees
                          from trainerEmp in trainerEmployees.DefaultIfEmpty()
                          join tuser in Context.Users.AsNoTracking() on trainerEmp.UserId equals tuser.Id into trainerUsers
                          from trainerUser in trainerUsers.DefaultIfEmpty()
                          join suser in Context.Users.AsNoTracking() on mp.SalesEmployeeId equals suser.Id into salesUsers
                          from salesUser in salesUsers.DefaultIfEmpty()
                          orderby mp.CreatedDate descending
                          select new
                          {
                              mp.Id,
                              mp.PackageId,
                              PackageName = p.Name,
                              PackageCode = p.PackageCode,
                              mp.Status,
                              mp.StartDate,
                              mp.EndDate,
                              mp.TotalSessions,
                              mp.UsedSessions,
                              mp.RemainingCheckins,
                              mp.PriceAtPurchase,
                              mp.FreezeStartDate,
                              mp.SuspendedUntil,
                              mp.SuspendedReason,
                              mp.TransferredToMemberId,
                              TransferredToMemberName = tu != null ? tu.FullName : null,
                              mp.TrainerId,
                              TrainerName = trainerUser != null ? trainerUser.FullName : null,
                              mp.ContractNumber,
                              mp.ContractDate,
                              mp.DiscountPercent,
                              mp.DiscountAmount,
                              mp.BonusMonths,
                              mp.BonusDays,
                              mp.BonusSessions,
                              mp.SalesEmployeeId,
                              SalesEmployeeName = salesUser != null ? salesUser.FullName : null,
                              mp.CustomerSignedDate,
                              mp.Terms,
                              mp.FreezeFee,
                              mp.LastTicketCode,
                              mp.TransferFee,
                              mp.FeePayer,
                              mp.NoteForAdmin,
                              mp.CreatedDate
                          }).ToListAsync(cancellationToken);

        return rows.Select(row => new MemberPackageDetailDto
        {
            Id = row.Id,
            PackageId = row.PackageId,
            PackageName = row.PackageName,
            PackageCode = row.PackageCode,
            Status = row.Status,
            StartDate = row.StartDate.ToString("yyyy-MM-dd"),
            EndDate = row.EndDate.ToString("yyyy-MM-dd"),
            TotalSessions = row.TotalSessions,
            UsedSessions = row.UsedSessions,
            RemainingSessions = row.RemainingCheckins,
            Price = row.PriceAtPurchase,
            FrozenFrom = row.FreezeStartDate?.ToString("yyyy-MM-dd"),
            FrozenUntil = row.SuspendedUntil?.ToString("yyyy-MM-dd"),
            FreezeReason = row.SuspendedReason,
            TransferredToMemberId = row.TransferredToMemberId?.ToString(),
            TransferredToMemberName = row.TransferredToMemberName,
            TrainerId = row.TrainerId,
            TrainerName = row.TrainerName,
            ContractNumber = row.ContractNumber,
            ContractDate = row.ContractDate?.ToString("yyyy-MM-dd"),
            DiscountPercent = row.DiscountPercent,
            DiscountAmount = row.DiscountAmount,
            BonusMonths = row.BonusMonths,
            BonusDays = row.BonusDays,
            BonusSessions = row.BonusSessions,
            SalesEmployeeId = row.SalesEmployeeId,
            SalesEmployeeName = row.SalesEmployeeName,
            CustomerSignedDate = row.CustomerSignedDate?.ToString("yyyy-MM-dd"),
            Terms = row.Terms,
            FreezeFee = row.FreezeFee,
            LastTicketCode = row.LastTicketCode,
            TransferFee = row.TransferFee,
            FeePayer = row.FeePayer,
            Note = SanitizeContractNote(row.NoteForAdmin),
            CreatedDate = row.CreatedDate
        }).ToList();
    }

    public Task<MemberPackage?> GetByIdAndMemberIdAsync(Guid id, Guid memberId, CancellationToken cancellationToken = default)
    {
        return DbSet.FirstOrDefaultAsync(mp => mp.Id == id && mp.MemberId == memberId, cancellationToken);
    }

    public async Task<PagedResult<AdminMemberPackageSummaryDto>> GetMemberPackagesPagedAsync(
        string? search,
        string? status,
        int? expiringInDays,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        var todayVn = DateOnly.FromDateTime(DateTime.UtcNow.AddHours(7));

        var query = from mp in DbSet.AsNoTracking()
                    join m in Context.Members.AsNoTracking() on mp.MemberId equals m.Id
                    join u in Context.Users.AsNoTracking() on m.UserId equals u.Id
                    join p in Context.Packages.AsNoTracking() on mp.PackageId equals p.Id
                    join c in Context.PackageCategories.AsNoTracking() on p.CategoryId equals c.Id into categories
                    from cat in categories.DefaultIfEmpty()
                    join tm in Context.Members.AsNoTracking() on mp.TransferredToMemberId equals tm.Id into targetMembers
                    from targetMember in targetMembers.DefaultIfEmpty()
                    join tu in Context.Users.AsNoTracking() on targetMember.UserId equals tu.Id into targetUsers
                    from targetUser in targetUsers.DefaultIfEmpty()
                    join tr in Context.Trainers.AsNoTracking() on mp.TrainerId equals tr.Id into trainers
                    from trainer in trainers.DefaultIfEmpty()
                    join te in Context.Employees.AsNoTracking() on trainer.EmployeeId equals te.Id into trainerEmployees
                    from trainerEmp in trainerEmployees.DefaultIfEmpty()
                    join tuser in Context.Users.AsNoTracking() on trainerEmp.UserId equals tuser.Id into trainerUsers
                    from trainerUser in trainerUsers.DefaultIfEmpty()
                    join suser in Context.Users.AsNoTracking() on mp.SalesEmployeeId equals suser.Id into salesUsers
                    from salesUser in salesUsers.DefaultIfEmpty()
                    select new
                    {
                        mp.Id,
                        mp.MemberId,
                        m.MemberCode,
                        MemberName = u.FullName,
                        MemberPhone = u.PhoneNumber,
                        mp.PackageId,
                        PackageName = p.Name,
                        p.PackageCode,
                        PackageDurationMonths = p.DurationMonths,
                        PackageDurationDays = p.DurationDays,
                        PackageTotalSessions = p.TotalSessions,
                        PackageBasePrice = p.Price,
                        CategoryName = cat != null ? cat.Name : null,
                        mp.Status,
                        mp.StartDate,
                        mp.EndDate,
                        mp.TotalSessions,
                        mp.UsedSessions,
                        mp.RemainingCheckins,
                        mp.PriceAtPurchase,
                        mp.SuspendedUntil,
                        mp.SuspendedReason,
                        mp.TransferredToMemberId,
                        TransferredToMemberCode = targetMember != null ? targetMember.MemberCode : null,
                        TransferredToMemberName = targetUser != null ? targetUser.FullName : null,
                        mp.TransferredAt,
                        mp.TrainerId,
                        TrainerName = trainerUser != null ? trainerUser.FullName : null,
                        TrainerPricePerSession = trainer != null ? (decimal?)trainer.PricePerSession : null,
                        mp.ContractNumber,
                        mp.ContractDate,
                        mp.DiscountPercent,
                        mp.DiscountAmount,
                        mp.BonusMonths,
                        mp.BonusDays,
                        mp.BonusSessions,
                        mp.SalesEmployeeId,
                        SalesEmployeeName = salesUser != null ? salesUser.FullName : null,
                        mp.CustomerSignedDate,
                        mp.Terms,
                        mp.FreezeStartDate,
                        mp.FreezeFee,
                        mp.LastTicketCode,
                        mp.TransferFee,
                        mp.FeePayer,
                        mp.NoteForAdmin,
                        mp.CreatedDate
                    };

        if (!string.IsNullOrWhiteSpace(search))
        {
            var pattern = $"%{search.Trim()}%";
            query = query.Where(x =>
                EF.Functions.ILike(x.MemberName, pattern) ||
                EF.Functions.ILike(x.MemberCode, pattern) ||
                (x.MemberPhone != null && EF.Functions.ILike(x.MemberPhone, pattern)) ||
                EF.Functions.ILike(x.PackageName, pattern) ||
                EF.Functions.ILike(x.PackageCode, pattern) ||
                (x.ContractNumber != null && EF.Functions.ILike(x.ContractNumber, pattern)) ||
                (x.LastTicketCode != null && EF.Functions.ILike(x.LastTicketCode, pattern)));
        }

        if (!string.IsNullOrWhiteSpace(status))
        {
            var requestedStatuses = status
                .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Select(s => s.ToUpperInvariant())
                .Distinct()
                .ToList();

            if (requestedStatuses.Count == 1)
            {
                var normalizedStatus = requestedStatuses[0];
                if (normalizedStatus == MemberPackageStatus.Active)
                {
                    query = query.Where(x => x.Status == MemberPackageStatus.Active && x.StartDate <= todayVn);
                }
                else if (normalizedStatus == MemberPackageStatus.Pending)
                {
                    query = query.Where(x => x.Status == MemberPackageStatus.Pending || (x.Status == MemberPackageStatus.Active && x.StartDate > todayVn));
                }
                else
                {
                    query = query.Where(x => x.Status == normalizedStatus);
                }
            }
            else if (requestedStatuses.Count > 1)
            {
                var includePending = requestedStatuses.Contains(MemberPackageStatus.Pending);
                var includeActive = requestedStatuses.Contains(MemberPackageStatus.Active);
                query = query.Where(x =>
                    requestedStatuses.Contains(x.Status) &&
                    (includePending || !includeActive || x.Status != MemberPackageStatus.Active || x.StartDate <= todayVn));
            }
        }

        if (expiringInDays.HasValue && expiringInDays.Value >= 0)
        {
            var maxEndDate = todayVn.AddDays(expiringInDays.Value);
            query = query.Where(x =>
                x.Status == MemberPackageStatus.Active &&
                x.EndDate >= todayVn &&
                x.EndDate <= maxEndDate);
        }

        var totalCount = await query.CountAsync(cancellationToken);

        var orderedQuery = expiringInDays.HasValue && expiringInDays.Value >= 0
            ? query.OrderBy(x => x.EndDate).ThenByDescending(x => x.CreatedDate)
            : query.OrderByDescending(x => x.CreatedDate);

        var rawItems = await orderedQuery
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        var items = rawItems.Select(x => new AdminMemberPackageSummaryDto(
            x.Id,
            x.MemberId,
            x.MemberCode,
            x.MemberName,
            x.MemberPhone,
            x.PackageId,
            x.PackageName,
            x.PackageCode,
            x.CategoryName,
            x.Status,
            x.StartDate.ToString("yyyy-MM-dd"),
            x.EndDate.ToString("yyyy-MM-dd"),
            ComputeDaysRemaining(x.Status, x.StartDate, x.EndDate, x.SuspendedUntil, todayVn),
            x.TotalSessions,
            x.UsedSessions,
            x.RemainingCheckins,
            x.PriceAtPurchase,
            x.SuspendedUntil.HasValue ? x.SuspendedUntil.Value.ToString("yyyy-MM-dd") : null,
            x.SuspendedReason,
            x.TransferredToMemberId,
            x.TransferredToMemberCode,
            x.TransferredToMemberName,
            x.TransferredAt,
            x.TrainerId,
            x.TrainerName,
            x.ContractNumber,
            x.ContractDate.HasValue ? x.ContractDate.Value.ToString("yyyy-MM-dd") : null,
            x.DiscountPercent,
            x.DiscountAmount,
            x.BonusMonths,
            x.BonusDays,
            x.BonusSessions,
            x.SalesEmployeeId,
            x.SalesEmployeeName,
            x.CustomerSignedDate.HasValue ? x.CustomerSignedDate.Value.ToString("yyyy-MM-dd") : null,
            x.Terms,
            x.FreezeStartDate.HasValue ? x.FreezeStartDate.Value.ToString("yyyy-MM-dd") : null,
            x.FreezeFee,
            x.LastTicketCode,
            x.TransferFee,
            x.FeePayer,
            SanitizeContractNote(x.NoteForAdmin),
            x.CreatedDate,
            x.PackageDurationMonths,
            x.PackageDurationDays,
            x.PackageTotalSessions,
            x.PackageBasePrice,
            x.TrainerPricePerSession)).ToList();

        return new PagedResult<AdminMemberPackageSummaryDto>(items, totalCount, page, pageSize);
    }

    public async Task<AdminMemberPackageDetailDto?> GetAdminMemberPackageDetailAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var todayVn = DateOnly.FromDateTime(DateTime.UtcNow.AddHours(7));

        var raw = await (from mp in DbSet.AsNoTracking()
                         where mp.Id == id
                         join m in Context.Members.AsNoTracking() on mp.MemberId equals m.Id
                         join u in Context.Users.AsNoTracking() on m.UserId equals u.Id
                         join p in Context.Packages.AsNoTracking() on mp.PackageId equals p.Id
                         join c in Context.PackageCategories.AsNoTracking() on p.CategoryId equals c.Id into categories
                         from cat in categories.DefaultIfEmpty()
                         join tm in Context.Members.AsNoTracking() on mp.TransferredToMemberId equals tm.Id into targetMembers
                         from targetMember in targetMembers.DefaultIfEmpty()
                         join tu in Context.Users.AsNoTracking() on targetMember.UserId equals tu.Id into targetUsers
                         from targetUser in targetUsers.DefaultIfEmpty()
                         join tr in Context.Trainers.AsNoTracking() on mp.TrainerId equals tr.Id into trainers
                         from trainer in trainers.DefaultIfEmpty()
                         join te in Context.Employees.AsNoTracking() on trainer.EmployeeId equals te.Id into trainerEmployees
                         from trainerEmp in trainerEmployees.DefaultIfEmpty()
                         join tuser in Context.Users.AsNoTracking() on trainerEmp.UserId equals tuser.Id into trainerUsers
                         from trainerUser in trainerUsers.DefaultIfEmpty()
                         join suser in Context.Users.AsNoTracking() on mp.SalesEmployeeId equals suser.Id into salesUsers
                         from salesUser in salesUsers.DefaultIfEmpty()
                         select new
                         {
                             mp.Id,
                             mp.MemberId,
                             m.MemberCode,
                             MemberName = u.FullName,
                             MemberPhone = u.PhoneNumber,
                             mp.PackageId,
                             PackageName = p.Name,
                             p.PackageCode,
                             p.DurationMonths,
                             p.DurationDays,
                             PackageTotalSessions = p.TotalSessions,
                             PackageBasePrice = p.Price,
                             CategoryName = cat != null ? cat.Name : null,
                             mp.Status,
                             mp.StartDate,
                             mp.EndDate,
                             mp.TotalSessions,
                             mp.UsedSessions,
                             mp.RemainingCheckins,
                             mp.PriceAtPurchase,
                             mp.SuspendedUntil,
                             mp.SuspendedReason,
                             mp.TransferredToMemberId,
                             TransferredToMemberCode = targetMember != null ? targetMember.MemberCode : null,
                             TransferredToMemberName = targetUser != null ? targetUser.FullName : null,
                             mp.TransferredAt,
                             mp.TrainerId,
                             TrainerName = trainerUser != null ? trainerUser.FullName : null,
                             TrainerPricePerSession = trainer != null ? (decimal?)trainer.PricePerSession : null,
                             mp.ContractNumber,
                             mp.ContractDate,
                             mp.DiscountPercent,
                             mp.DiscountAmount,
                             mp.BonusMonths,
                             mp.BonusDays,
                             mp.BonusSessions,
                             mp.SalesEmployeeId,
                             SalesEmployeeName = salesUser != null ? salesUser.FullName : null,
                             mp.CustomerSignedDate,
                             mp.Terms,
                             mp.FreezeStartDate,
                             mp.FreezeFee,
                             mp.LastTicketCode,
                             mp.TransferFee,
                             mp.FeePayer,
                             mp.NoteForAdmin,
                             mp.CreatedDate,
                             mp.LastModifiedDate,
                             mp.BranchName,
                             mp.VatPercent,
                             mp.VatAmount,
                             mp.CompanyTaxCode,
                             mp.CompanyName,
                             mp.CompanyAddress,
                             mp.CompanyEmail,
                             mp.ExpectedStartDate,
                             mp.ActivatedAt,
                             mp.ExpiredAt,
                             mp.CancelledAt,
                             mp.CancelReason,
                             mp.CancelledByName
                         }).FirstOrDefaultAsync(cancellationToken);

        if (raw is null)
        {
            return null;
        }

        var invoices = await (from inv in Context.Invoices.AsNoTracking()
                              where inv.ReferenceId == id
                              join pay in Context.Payments.AsNoTracking() on inv.Id equals pay.InvoiceId into payments
                              from payment in payments.OrderByDescending(p => p.CreatedDate).Take(1).DefaultIfEmpty()
                              orderby inv.IssuedAt descending
                              select new MemberPackageInvoiceItemDto(
                                  inv.Id,
                                  inv.InvoiceNumber,
                                  inv.ReferenceType,
                                  inv.TotalAmount,
                                  inv.Status,
                                  payment != null ? payment.Method : null,
                                  inv.IssuedAt,
                                  inv.PaidAt,
                                  1,
                                  "Thanh toán đủ",
                                  raw.BranchName,
                                  raw.SalesEmployeeName,
                                  null)).ToListAsync(cancellationToken);

        var summary = new AdminMemberPackageSummaryDto(
            raw.Id,
            raw.MemberId,
            raw.MemberCode,
            raw.MemberName,
            raw.MemberPhone,
            raw.PackageId,
            raw.PackageName,
            raw.PackageCode,
            raw.CategoryName,
            raw.Status,
            raw.StartDate.ToString("yyyy-MM-dd"),
            raw.EndDate.ToString("yyyy-MM-dd"),
            ComputeDaysRemaining(raw.Status, raw.StartDate, raw.EndDate, raw.SuspendedUntil, todayVn),
            raw.TotalSessions,
            raw.UsedSessions,
            raw.RemainingCheckins,
            raw.PriceAtPurchase,
            raw.SuspendedUntil.HasValue ? raw.SuspendedUntil.Value.ToString("yyyy-MM-dd") : null,
            raw.SuspendedReason,
            raw.TransferredToMemberId,
            raw.TransferredToMemberCode,
            raw.TransferredToMemberName,
            raw.TransferredAt,
            raw.TrainerId,
            raw.TrainerName,
            raw.ContractNumber,
            raw.ContractDate.HasValue ? raw.ContractDate.Value.ToString("yyyy-MM-dd") : null,
            raw.DiscountPercent,
            raw.DiscountAmount,
            raw.BonusMonths,
            raw.BonusDays,
            raw.BonusSessions,
            raw.SalesEmployeeId,
            raw.SalesEmployeeName,
            raw.CustomerSignedDate.HasValue ? raw.CustomerSignedDate.Value.ToString("yyyy-MM-dd") : null,
            raw.Terms,
            raw.FreezeStartDate.HasValue ? raw.FreezeStartDate.Value.ToString("yyyy-MM-dd") : null,
            raw.FreezeFee,
            raw.LastTicketCode,
            raw.TransferFee,
            raw.FeePayer,
            SanitizeContractNote(raw.NoteForAdmin),
            raw.CreatedDate,
            raw.DurationMonths,
            raw.DurationDays,
            raw.PackageTotalSessions,
            raw.PackageBasePrice,
            raw.TrainerPricePerSession);

        var freezeHistoryRaw = await Context.MemberPackageFreezeHistories.AsNoTracking()
            .Where(f => f.MemberPackageId == id)
            .OrderByDescending(f => f.FreezeNumber)
            .ToListAsync(cancellationToken);

        var freezeHistory = freezeHistoryRaw.Select(f => new MemberPackageFreezeHistoryItemDto(
            f.Id,
            string.IsNullOrWhiteSpace(f.TicketCode)
                ? $"BL-{f.CreatedDate.AddHours(7):yyyyMMdd}-{f.Id.ToString("N")[..6].ToUpperInvariant()}"
                : f.TicketCode,
            f.FreezeNumber,
            f.FreezeStartDate.ToString("yyyy-MM-dd"),
            f.ResumeDate.ToString("yyyy-MM-dd"),
            f.ActualResumeDate.HasValue ? f.ActualResumeDate.Value.ToString("yyyy-MM-dd") : null,
            f.FreezeDays,
            f.FreezeFee,
            f.ReceiptCode,
            f.Reason,
            f.Note,
            f.Status,
            f.CreatedDate)).ToList();

        var renewalHistoryRaw = await Context.MemberPackageRenewalHistories.AsNoTracking()
            .Where(r => r.MemberPackageId == id)
            .OrderByDescending(r => r.RenewalNumber)
            .ToListAsync(cancellationToken);

        var renewalHistory = renewalHistoryRaw.Select(r => new MemberPackageRenewalHistoryItemDto(
            r.Id,
            string.IsNullOrWhiteSpace(r.TicketCode)
                ? $"GH-{r.CreatedDate.AddHours(7):yyyyMMdd}-{r.Id.ToString("N")[..6].ToUpperInvariant()}"
                : r.TicketCode,
            r.RenewalNumber,
            r.PreviousEndDate.ToString("yyyy-MM-dd"),
            r.NewEndDate.ToString("yyyy-MM-dd"),
            r.AddedMonths,
            r.AddedDays,
            r.AddedSessions,
            r.RenewalFee,
            r.ReceiptCode,
            r.Note,
            r.CreatedByName,
            r.CreatedDate)).ToList();

        var assistantTrainers = await (from mpt in Context.MemberPackageTrainers.AsNoTracking()
                                       where mpt.MemberPackageId == id
                                       join tr in Context.Trainers.AsNoTracking() on mpt.TrainerId equals tr.Id
                                       join te in Context.Employees.AsNoTracking() on tr.EmployeeId equals te.Id
                                       join tu in Context.Users.AsNoTracking() on te.UserId equals tu.Id
                                       select new MemberPackageTrainerItemDto(mpt.TrainerId, tu.FullName, mpt.IsPrimary))
            .ToListAsync(cancellationToken);

        var checkinHistoryRaw = await (from mc in Context.MemberCheckins.AsNoTracking()
                                       where mc.MemberPackageId == id
                                       orderby mc.CheckInAt descending
                                       select new
                                       {
                                           mc.Id,
                                           mc.CheckInAt,
                                           mc.CheckOutAt,
                                           mc.Method,
                                           mc.Status,
                                           mc.Note
                                       }).ToListAsync(cancellationToken);

        var checkinHistory = checkinHistoryRaw.Select(mc => new MemberPackageCheckinItemDto(
            mc.Id,
            raw.MemberCode,
            raw.MemberName,
            mc.CheckInAt.ToString("yyyy-MM-dd"),
            raw.BranchName,
            mc.CheckInAt.ToString("HH:mm"),
            mc.CheckOutAt.HasValue ? mc.CheckOutAt.Value.ToString("HH:mm") : null,
            mc.Status,
            "Check-in",
            raw.TrainerName,
            mc.Method,
            raw.TotalSessions.HasValue ? 1 : 0,
            string.Equals(mc.Status, "SUCCESS", StringComparison.OrdinalIgnoreCase),
            mc.Note)).ToList();

        var totalPaid = invoices
            .Where(i =>
                string.Equals(i.Status, InvoiceStatus.Paid, StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(i.ReferenceType, InvoiceReferenceType.PackageFreeze, StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(i.ReferenceType, InvoiceReferenceType.PackageTransfer, StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(i.ReferenceType, InvoiceReferenceType.PackageCancellation, StringComparison.OrdinalIgnoreCase))
            .Sum(i => i.Amount);
        var totalAmountWithVat = raw.PriceAtPurchase + raw.VatAmount;
        var remainingDebt = Math.Max(0, totalAmountWithVat - totalPaid);
        var paymentStatus = remainingDebt <= 0 ? "Đã thanh toán" : (totalPaid > 0 ? "Thanh toán một phần" : "Chưa thanh toán");
        var totalFreezeDays = freezeHistory.Sum(f => f.FreezeDays);
        var effectiveEndDate = raw.EndDate.AddDays(totalFreezeDays).ToString("yyyy-MM-dd");

        var companyInvoice = (!string.IsNullOrWhiteSpace(raw.CompanyTaxCode) || !string.IsNullOrWhiteSpace(raw.CompanyName))
            ? new MemberPackageCompanyInvoiceDto(raw.CompanyTaxCode, raw.CompanyName, raw.CompanyAddress, raw.CompanyEmail)
            : null;

        var freezeLifecycle = new MemberPackageFreezeLifecycleDto(
            raw.ActivatedAt,
            raw.ExpiredAt,
            raw.CancelledAt,
            raw.CancelReason,
            raw.CancelledByName,
            freezeHistory.Count,
            totalFreezeDays,
            raw.LastModifiedDate);

        var paymentSummary = new MemberPackagePaymentSummaryDto(
            totalPaid,
            remainingDebt,
            paymentStatus,
            raw.PriceAtPurchase,
            raw.TotalSessions is > 0 ? Math.Round(raw.PriceAtPurchase / raw.TotalSessions.Value, 0) : null,
            raw.VatAmount,
            invoices.Where(i => i.PaidAt.HasValue).Select(i => i.PaidAt).FirstOrDefault());

        var usageBenefits = new MemberPackageUsageBenefitsDto(
            "Cố định",
            raw.TotalSessions.HasValue ? "Theo buổi" : "Theo thời gian",
            raw.DurationDays > 0 ? Math.Max(1, raw.DurationDays / 30) : 0,
            raw.TotalSessions,
            raw.DurationDays,
            "Tất cả các ngày",
            "Tất cả",
            "Tất cả",
            string.IsNullOrWhiteSpace(raw.BranchName) ? "Tất cả" : raw.BranchName,
            string.IsNullOrWhiteSpace(raw.CategoryName) ? [] : [raw.CategoryName],
            []);

        var contractHistorySummary = new MemberPackageContractHistorySummaryDto(
            raw.ContractDate.HasValue ? raw.ContractDate.Value.ToString("yyyy-MM-dd") : null,
            raw.CustomerSignedDate.HasValue ? raw.CustomerSignedDate.Value.ToString("yyyy-MM-dd") : null,
            raw.CreatedDate,
            raw.ExpectedStartDate.HasValue ? raw.ExpectedStartDate.Value.ToString("yyyy-MM-dd") : raw.StartDate.ToString("yyyy-MM-dd"),
            raw.CustomerSignedDate.HasValue ? "Đã ký" : "Chưa ký");

        return new AdminMemberPackageDetailDto(
            summary,
            invoices,
            null,
            raw.BranchName,
            raw.TotalSessions.HasValue ? "PT" : "Standard",
            effectiveEndDate,
            raw.VatPercent,
            raw.VatAmount,
            totalAmountWithVat,
            totalPaid,
            remainingDebt,
            companyInvoice,
            assistantTrainers,
            freezeLifecycle,
            freezeHistory,
            renewalHistory,
            paymentSummary,
            usageBenefits,
            contractHistorySummary,
            checkinHistory);
    }


    public async Task<string> GenerateNextContractNumberAsync(DateOnly date, CancellationToken cancellationToken = default)
    {
        var prefix = $"HD-{date:yyyyMMdd}-";
        var existingCodes = await Context.MemberPackages
            .AsNoTracking()
            .Where(mp => mp.ContractNumber != null && mp.ContractNumber.StartsWith(prefix))
            .Select(mp => mp.ContractNumber!)
            .ToListAsync(cancellationToken);

        return BuildNextSequentialCode(prefix, existingCodes);
    }


    internal static string BuildNextSequentialCode(string prefix, IEnumerable<string> existingCodes)
    {
        var maxSeq = 0;
        foreach (var code in existingCodes)
        {
            if (code.Length <= prefix.Length) continue;
            var suffix = code[prefix.Length..];
            if (int.TryParse(suffix, out var seq) && seq > maxSeq)
            {
                maxSeq = seq;
            }
        }

        return $"{prefix}{(maxSeq + 1):D4}";
    }

    internal static async Task<decimal> GetContractPaidAmountAsync(ApplicationDbContext context, Guid memberPackageId, CancellationToken cancellationToken)
    {
        return await context.Invoices.AsNoTracking()
            .Where(i =>
                i.ReferenceId == memberPackageId &&
                i.Status == "PAID" &&
                i.ReferenceType != "PACKAGE_FREEZE" &&
                i.ReferenceType != "PACKAGE_TRANSFER" &&
                i.ReferenceType != "PACKAGE_CANCELLATION")
            .SumAsync(i => i.TotalAmount, cancellationToken);
    }

    internal static async Task<List<TicketInvoiceItemDto>> GetTicketInvoicesAsync(ApplicationDbContext context, Guid? invoiceId, CancellationToken cancellationToken)
    {
        if (!invoiceId.HasValue) return [];

        return await (from inv in context.Invoices.AsNoTracking()
                      where inv.Id == invoiceId.Value
                      select new TicketInvoiceItemDto
                      {
                          InvoiceId = inv.Id,
                          InvoiceNumber = inv.InvoiceNumber,
                          TotalAmount = inv.TotalAmount,
                          PaidAmount = inv.Status == "PAID" ? inv.TotalAmount : 0m,
                          Status = inv.Status,
                          PaymentMethod = context.Payments.AsNoTracking()
                              .Where(p => p.InvoiceId == inv.Id)
                              .OrderByDescending(p => p.Status == "SUCCESS")
                              .ThenByDescending(p => p.CreatedDate)
                              .Select(p => p.Method)
                              .FirstOrDefault(),
                          IssuedAt = inv.IssuedAt
                      }).ToListAsync(cancellationToken);
    }

    public async Task<MemberPackage?> FindOverlappingTargetPackageAsync(
        Guid targetMemberId,
        Guid packageId,
        DateOnly startDate,
        Guid? targetTrainerId,
        bool isPtPackage,
        CancellationToken cancellationToken = default)
    {
        var query = DbSet.AsNoTracking()
            .Where(x => x.MemberId == targetMemberId &&
                        x.PackageId == packageId &&
                        x.EndDate >= startDate &&
                        (x.Status == MemberPackageStatus.Active ||
                         x.Status == MemberPackageStatus.Suspended ||
                         x.Status == MemberPackageStatus.Pending));

        if (isPtPackage)
        {
            query = targetTrainerId.HasValue
                ? query.Where(x => x.TrainerId == targetTrainerId.Value)
                : query.Where(x => !x.TrainerId.HasValue);
        }

        return await query
            .OrderByDescending(x => x.EndDate)
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<MemberPackage?> ResolveRenewalTargetAsync(
        Guid memberId,
        Guid? requestedPackageId,
        CancellationToken cancellationToken = default)
    {
        if (requestedPackageId.HasValue)
        {
            var requestedPackage = await GetByIdAndMemberIdAsync(requestedPackageId.Value, memberId, cancellationToken);
            if (requestedPackage is not null)
            {
                return requestedPackage;
            }
        }

        var activePackage = await GetActiveByMemberIdAsync(memberId, cancellationToken);
        if (activePackage is not null)
        {
            return activePackage;
        }

        return await DbSet
            .Where(memberPackage => memberPackage.MemberId == memberId)
            .OrderByDescending(memberPackage => memberPackage.CreatedDate)
            .FirstOrDefaultAsync(cancellationToken);
    }

    private static string? SanitizeContractNote(string? note)
    {
        if (string.IsNullOrWhiteSpace(note))
        {
            return null;
        }

        var trimmed = note.Trim();
        if (trimmed.StartsWith(MemberViolationPolicy.ViolationSuspendReasonPrefix, StringComparison.OrdinalIgnoreCase) ||
            trimmed.StartsWith("Khóa dịch vụ", StringComparison.OrdinalIgnoreCase) ||
            trimmed.StartsWith("Khóa gói tập", StringComparison.OrdinalIgnoreCase) ||
            trimmed.StartsWith("Khóa tài khoản", StringComparison.OrdinalIgnoreCase) ||
            trimmed.Contains("do vi phạm (HVVP-", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        return trimmed;
    }
}