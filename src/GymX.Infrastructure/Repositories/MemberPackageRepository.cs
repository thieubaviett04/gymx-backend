using GymX.Application.Common.Interfaces.Repositories;
using GymX.Application.Modules.Members.DTOs.Response;
using GymX.Domain.Common.Models;
using GymX.Domain.Constants;
using GymX.Domain.Entities.Members;
using GymX.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace GymX.Infrastructure.Repositories;

public class MemberPackageRepository(ApplicationDbContext context) : GenericRepository<MemberPackage>(context), IMemberPackageRepository
{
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
            var normalizedSearch = search.Trim().ToLower();
            query = query.Where(x =>
                x.MemberName.ToLower().Contains(normalizedSearch) ||
                x.MemberCode.ToLower().Contains(normalizedSearch) ||
                (x.MemberPhone != null && x.MemberPhone.Contains(normalizedSearch)) ||
                x.PackageName.ToLower().Contains(normalizedSearch) ||
                x.PackageCode.ToLower().Contains(normalizedSearch) ||
                (x.ContractNumber != null && x.ContractNumber.ToLower().Contains(normalizedSearch)) ||
                (x.LastTicketCode != null && x.LastTicketCode.ToLower().Contains(normalizedSearch)));
        }

        if (!string.IsNullOrWhiteSpace(status))
        {
            var normalizedStatus = status.Trim().ToUpperInvariant();
            query = query.Where(x => x.Status == normalizedStatus);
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

        var rawItems = await query
            .OrderByDescending(x => x.CreatedDate)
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
            x.EndDate.DayNumber - todayVn.DayNumber,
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
                                  inv.PaidAt)).ToListAsync(cancellationToken);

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
            raw.EndDate.DayNumber - todayVn.DayNumber,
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

        return new AdminMemberPackageDetailDto(summary, invoices);
    }
}
