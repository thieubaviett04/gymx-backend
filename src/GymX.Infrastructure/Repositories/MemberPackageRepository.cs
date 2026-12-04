using GymX.Application.Common.Interfaces.Repositories;
using GymX.Application.Modules.Members.DTOs.Response;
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
            string.Equals(status, MemberPackageStatus.TransferredOut, StringComparison.OrdinalIgnoreCase))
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

    public async Task<List<MemberPackageDetailDto>> GetPackagesByMemberIdAsync(Guid memberId, CancellationToken cancellationToken = default)
    {
        return await (from mp in DbSet.AsNoTracking()
                      where mp.MemberId == memberId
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
                      select new MemberPackageDetailDto
                      {
                          Id = mp.Id,
                          PackageId = mp.PackageId,
                          PackageName = p.Name,
                          PackageCode = p.PackageCode,
                          Status = mp.Status,
                          StartDate = mp.StartDate.ToString("yyyy-MM-dd"),
                          EndDate = mp.EndDate.ToString("yyyy-MM-dd"),
                          TotalSessions = mp.TotalSessions,
                          UsedSessions = mp.UsedSessions,
                          RemainingSessions = mp.RemainingCheckins,
                          Price = mp.PriceAtPurchase,
                          FrozenFrom = mp.FreezeStartDate.HasValue ? mp.FreezeStartDate.Value.ToString("yyyy-MM-dd") : null,
                          FrozenUntil = mp.SuspendedUntil.HasValue ? ((DateOnly)mp.SuspendedUntil!).ToString("yyyy-MM-dd") : null,
                          FreezeReason = mp.SuspendedReason,
                          TransferredToMemberId = mp.TransferredToMemberId.HasValue ? mp.TransferredToMemberId!.Value.ToString() : null,
                          TransferredToMemberName = tu != null ? tu.FullName : null,
                          TrainerId = mp.TrainerId,
                          TrainerName = trainerUser != null ? trainerUser.FullName : null,
                          ContractNumber = mp.ContractNumber,
                          ContractDate = mp.ContractDate.HasValue ? mp.ContractDate.Value.ToString("yyyy-MM-dd") : null,
                          DiscountPercent = mp.DiscountPercent,
                          DiscountAmount = mp.DiscountAmount,
                          BonusMonths = mp.BonusMonths,
                          BonusDays = mp.BonusDays,
                          BonusSessions = mp.BonusSessions,
                          SalesEmployeeId = mp.SalesEmployeeId,
                          SalesEmployeeName = salesUser != null ? salesUser.FullName : null,
                          CustomerSignedDate = mp.CustomerSignedDate.HasValue ? mp.CustomerSignedDate.Value.ToString("yyyy-MM-dd") : null,
                          Terms = mp.Terms,
                          FreezeFee = mp.FreezeFee,
                          LastTicketCode = mp.LastTicketCode,
                          TransferFee = mp.TransferFee,
                          FeePayer = mp.FeePayer,
                          Note = mp.NoteForAdmin,
                          CreatedDate = mp.CreatedDate
                      }).ToListAsync(cancellationToken);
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
            var normalizedStatus = status.Trim().ToUpperInvariant();
            if (normalizedStatus == "ACTIVE")
            {
                query = query.Where(x => x.Status == MemberPackageStatus.Active && x.StartDate <= todayVn);
            }
            else if (normalizedStatus == "PENDING")
            {
                query = query.Where(x => x.Status == "PENDING" || (x.Status == MemberPackageStatus.Active && x.StartDate > todayVn));
            }
            else
            {
                query = query.Where(x => x.Status == normalizedStatus);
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
            x.NoteForAdmin,
            x.CreatedDate)).ToList();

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
                             p.DurationDays,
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
            raw.NoteForAdmin,
            raw.CreatedDate);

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

        var invoices = await GetTicketInvoicesAsync(row.r.InvoiceId, cancellationToken);
        var contractPaid = await GetContractPaidAmountAsync(row.mp.Id, cancellationToken);
        var currentTotal = row.mp.PriceAtPurchase + row.mp.VatAmount;
        var isActive = string.Equals(row.r.Status, GymX.Domain.Constants.Members.RenewalTicketStatus.Active, StringComparison.OrdinalIgnoreCase);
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
                    where f.Status != GymX.Domain.Constants.Members.FreezeTicketStatus.Deleted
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
                         where f.Id == ticketId && f.Status != GymX.Domain.Constants.Members.FreezeTicketStatus.Deleted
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

        var invoices = await GetTicketInvoicesAsync(row.f.InvoiceId, cancellationToken);
        var contractPaid = await GetContractPaidAmountAsync(row.mp.Id, cancellationToken);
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
            query = query.Where(x => x.Status == normalized);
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
            Status = x.Status,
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

        var invoices = await GetTicketInvoicesAsync(row.t.InvoiceId, cancellationToken);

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
            Status = row.t.Status,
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
                    where c.Status != GymX.Domain.Constants.Members.CancellationTicketStatus.Deleted
                    join mp in Context.MemberPackages.AsNoTracking() on c.MemberPackageId equals mp.Id
                    join m in Context.Members.AsNoTracking() on c.MemberId equals m.Id
                    join u in Context.Users.AsNoTracking() on m.UserId equals u.Id
                    join p in Context.Packages.AsNoTracking() on mp.PackageId equals p.Id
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
                        c.RefundAmount,
                        c.RefundDate,
                        c.Reason,
                        c.Status,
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
            RefundAmount = x.RefundAmount,
            RefundDate = x.RefundDate?.ToString("yyyy-MM-dd"),
            Reason = x.Reason,
            Status = x.Status,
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
                         select new
                         {
                             c,
                             mp,
                             m.MemberCode,
                             MemberName = u.FullName,
                             MemberPhone = u.PhoneNumber,
                             PackageName = p.Name,
                             PackageTotalSessions = p.TotalSessions
                         }).FirstOrDefaultAsync(cancellationToken);

        if (row == null) return null;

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
            RefundAmount = row.c.RefundAmount,
            RefundDate = row.c.RefundDate?.ToString("yyyy-MM-dd"),
            RefundPaymentMethod = row.c.RefundPaymentMethod,
            ExpenseId = row.c.ExpenseId,
            Reason = row.c.Reason,
            Note = row.c.Note,
            PreviousPackageStatus = row.c.PreviousPackageStatus,
            Status = row.c.Status,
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
                NewRemainingDebt = row.c.Status == GymX.Domain.Constants.Members.CancellationTicketStatus.Revoked
                    ? Math.Max(0m, row.mp.PriceAtPurchase + row.mp.VatAmount - row.c.TotalPaidSnapshot)
                    : 0m,
                PreviousStatus = row.c.PreviousPackageStatus,
                NewStatus = row.mp.Status
            },
            Invoices = []
        };
    }

    private async Task<decimal> GetContractPaidAmountAsync(Guid memberPackageId, CancellationToken cancellationToken)
    {
        return await Context.Invoices.AsNoTracking()
            .Where(i =>
                i.ReferenceId == memberPackageId &&
                i.Status == "PAID" &&
                i.ReferenceType != "PACKAGE_FREEZE" &&
                i.ReferenceType != "PACKAGE_TRANSFER" &&
                i.ReferenceType != "PACKAGE_CANCELLATION")
            .SumAsync(i => i.TotalAmount, cancellationToken);
    }

    private async Task<List<TicketInvoiceItemDto>> GetTicketInvoicesAsync(Guid? invoiceId, CancellationToken cancellationToken)
    {
        if (!invoiceId.HasValue) return [];

        return await (from inv in Context.Invoices.AsNoTracking()
                      where inv.Id == invoiceId.Value
                      select new TicketInvoiceItemDto
                      {
                          InvoiceId = inv.Id,
                          InvoiceNumber = inv.InvoiceNumber,
                          TotalAmount = inv.TotalAmount,
                          PaidAmount = inv.Status == "PAID" ? inv.TotalAmount : 0m,
                          Status = inv.Status,
                          PaymentMethod = Context.Payments.AsNoTracking()
                              .Where(p => p.InvoiceId == inv.Id)
                              .OrderByDescending(p => p.Status == "SUCCESS")
                              .ThenByDescending(p => p.CreatedDate)
                              .Select(p => p.Method)
                              .FirstOrDefault(),
                          IssuedAt = inv.IssuedAt
                      }).ToListAsync(cancellationToken);
    }
}
