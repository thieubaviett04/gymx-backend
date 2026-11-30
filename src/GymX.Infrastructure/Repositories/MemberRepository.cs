using GymX.Application.Common.Interfaces.Repositories;
using GymX.Application.Modules.Members.DTOs.Response;
using GymX.Domain.Common.Models;
using GymX.Domain.Constants;
using GymX.Domain.Entities.Members;
using GymX.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace GymX.Infrastructure.Repositories;

public class MemberRepository(ApplicationDbContext context) : GenericRepository<Member>(context), IMemberRepository
{
    public Task<Member?> GetByUserIdAsync(Guid userId, CancellationToken cancellationToken = default)
        => DbSet.FirstOrDefaultAsync(m => m.UserId == userId && !m.IsDeleted, cancellationToken);

    public Task<MemberProfileDto?> GetProfileByUserIdAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        return DbSet
            .AsNoTracking()
            .Where(m => m.UserId == userId && !m.IsDeleted)
            .Select(m => new MemberProfileDto
            {
                MemberCode = m.MemberCode,
                JoinDate = m.JoinDate,
                EmergencyContactName = m.EmergencyContactName,
                EmergencyContactPhone = m.EmergencyContactPhone,
                HealthNote = m.HealthNote,
                MemberStatus = m.MemberStatus
            })
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<string> GenerateNextMemberCodeAsync(CancellationToken cancellationToken = default)
    {
        var latestCode = await DbSet
            .IgnoreQueryFilters()
            .Where(m => m.MemberCode.StartsWith("HV"))
            .OrderByDescending(m => m.MemberCode)
            .Select(m => m.MemberCode)
            .FirstOrDefaultAsync(cancellationToken);

        if (!string.IsNullOrEmpty(latestCode) && int.TryParse(latestCode[2..], out var num))
        {
            return $"HV{(num + 1):D4}";
        }

        var fallbackCode = await DbSet
            .IgnoreQueryFilters()
            .Where(m => m.MemberCode.StartsWith("MEM"))
            .OrderByDescending(m => m.MemberCode)
            .Select(m => m.MemberCode)
            .FirstOrDefaultAsync(cancellationToken);

        if (!string.IsNullOrEmpty(fallbackCode) && int.TryParse(fallbackCode[3..], out var memNum))
        {
            return $"HV{(memNum + 1):D4}";
        }

        return "HV0001";
    }

    public Task<bool> HasActiveMemberPackageAsync(Guid memberId, CancellationToken cancellationToken = default)
    {
        return Context.MemberPackages
            .AnyAsync(p => p.MemberId == memberId && (p.Status == MemberPackageStatus.Active || p.Status == MemberPackageStatus.Suspended), cancellationToken);
    }

    public Task<Member?> GetByMemberCodeAsync(string memberCode, CancellationToken cancellationToken = default)
    {
        return DbSet.FirstOrDefaultAsync(m => m.MemberCode == memberCode && !m.IsDeleted, cancellationToken);
    }

    public async Task<PagedResult<MemberSummaryDto>> GetMembersPagedAsync(
        string? search,
        string? status,
        int pageIndex,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        var query = Context.Members.AsNoTracking().Where(m => !m.IsDeleted);

        if (!string.IsNullOrWhiteSpace(status))
        {
            var stat = status.Trim().ToUpperInvariant();
            query = query.Where(m => m.MemberStatus == stat);
        }

        var combinedQuery = from m in query
            join u in Context.Users.AsNoTracking() on m.UserId equals u.Id
            select new
            {
                Member = m,
                User = u
            };

        if (!string.IsNullOrWhiteSpace(search))
        {
            var keyword = search.Trim().ToLower();
            combinedQuery = combinedQuery.Where(x =>
                x.Member.MemberCode.ToLower().Contains(keyword) ||
                x.User.FullName.ToLower().Contains(keyword) ||
                (x.User.Email != null && x.User.Email.ToLower().Contains(keyword)) ||
                (x.User.PhoneNumber != null && x.User.PhoneNumber.Contains(keyword)));
        }

        var totalCount = await combinedQuery.LongCountAsync(cancellationToken);

        var memberItems = await combinedQuery
            .OrderByDescending(x => x.Member.CreatedDate)
            .Skip((pageIndex - 1) * pageSize)
            .Take(pageSize)
            .Select(x => new
            {
                x.Member.Id,
                x.Member.UserId,
                x.Member.MemberCode,
                x.User.FullName,
                x.User.Email,
                x.User.PhoneNumber,
                x.User.AvatarUrl,
                x.Member.MemberStatus,
                x.Member.JoinDate,
                x.Member.CreatedDate
            })
            .ToListAsync(cancellationToken);

        var memberIds = memberItems.Select(x => x.Id).ToList();

        var activePackages = await Context.MemberPackages
            .AsNoTracking()
            .Where(mp => memberIds.Contains(mp.MemberId) && (mp.Status == MemberPackageStatus.Active || mp.Status == MemberPackageStatus.Suspended))
            .Join(Context.Packages.AsNoTracking(), mp => mp.PackageId, p => p.Id, (mp, p) => new
            {
                mp.MemberId,
                PackageName = p.Name,
                mp.EndDate,
                mp.Status
            })
            .ToListAsync(cancellationToken);

        var activePackageDict = activePackages
            .GroupBy(p => p.MemberId)
            .ToDictionary(g => g.Key, g => g.OrderByDescending(p => p.EndDate).First());

        var items = memberItems.Select(x =>
        {
            activePackageDict.TryGetValue(x.Id, out var activePkg);
            return new MemberSummaryDto
            {
                Id = x.Id,
                UserId = x.UserId,
                MemberCode = x.MemberCode,
                FullName = x.FullName,
                Email = x.Email,
                PhoneNumber = x.PhoneNumber,
                AvatarUrl = x.AvatarUrl,
                Status = x.MemberStatus,
                ActivePackageName = activePkg?.PackageName,
                ActivePackageExpiry = activePkg != null ? activePkg.EndDate.ToString("yyyy-MM-dd") : null,
                JoinedAt = x.JoinDate.ToString("yyyy-MM-dd"),
                CreatedDate = x.CreatedDate
            };
        }).ToList();

        return new PagedResult<MemberSummaryDto>(items, totalCount, pageIndex, pageSize);
    }

    public async Task<MemberDetailDto?> GetMemberDetailByIdAsync(Guid memberId, CancellationToken cancellationToken = default)
    {
        var raw = await (from m in Context.Members.AsNoTracking()
                         where m.Id == memberId && !m.IsDeleted
                         join u in Context.Users.AsNoTracking() on m.UserId equals u.Id
                         select new
                         {
                             Member = m,
                             User = u
                         }).FirstOrDefaultAsync(cancellationToken);

        if (raw == null)
        {
            return null;
        }

        var activePkgRaw = await (from mp in Context.MemberPackages.AsNoTracking()
                                  where mp.MemberId == memberId && (mp.Status == MemberPackageStatus.Active || mp.Status == MemberPackageStatus.Suspended)
                                  join p in Context.Packages.AsNoTracking() on mp.PackageId equals p.Id
                                  orderby mp.EndDate descending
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
                                      FrozenUntil = mp.SuspendedUntil.HasValue ? mp.SuspendedUntil.Value.ToString("yyyy-MM-dd") : null,
                                      FreezeReason = mp.SuspendedReason,
                                      CreatedDate = mp.CreatedDate
                                  }).FirstOrDefaultAsync(cancellationToken);

        var totalCheckins = await Context.MemberCheckins
            .CountAsync(c => c.MemberId == memberId, cancellationToken);

        var lastCheckin = await Context.MemberCheckins
            .Where(c => c.MemberId == memberId)
            .OrderByDescending(c => c.CheckInAt)
            .Select(c => (DateTime?)c.CheckInAt)
            .FirstOrDefaultAsync(cancellationToken);

        return new MemberDetailDto
        {
            Id = raw.Member.Id,
            UserId = raw.User.Id,
            MemberCode = raw.Member.MemberCode,
            FullName = raw.User.FullName,
            Email = raw.User.Email,
            PhoneNumber = raw.User.PhoneNumber,
            AvatarUrl = raw.User.AvatarUrl,
            DateOfBirth = raw.User.DateOfBirth.HasValue ? raw.User.DateOfBirth.Value.ToString("yyyy-MM-dd") : null,
            Gender = raw.User.Gender,
            Address = raw.User.Address,
            EmergencyContactName = raw.Member.EmergencyContactName,
            EmergencyContactPhone = raw.Member.EmergencyContactPhone,
            HealthNote = raw.Member.HealthNote,
            Status = raw.Member.MemberStatus,
            JoinedAt = raw.Member.JoinDate.ToString("yyyy-MM-dd"),
            CreatedDate = raw.Member.CreatedDate,
            ActivePackage = activePkgRaw,
            TotalCheckins = totalCheckins,
            LastCheckinAt = lastCheckin.HasValue ? lastCheckin.Value.ToString("yyyy-MM-ddTHH:mm:ss") : null
        };
    }

    public async Task<PagedResult<MemberCheckinDto>> GetCheckinHistoryPagedAsync(
        Guid memberId,
        int pageIndex,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        var query = Context.MemberCheckins.AsNoTracking().Where(c => c.MemberId == memberId);
        var totalCount = await query.LongCountAsync(cancellationToken);

        var items = await (from c in query
                           join u in Context.Users.AsNoTracking() on c.VerifiedBy equals u.Id into users
                           from u in users.DefaultIfEmpty()
                           orderby c.CheckInAt descending
                           select new MemberCheckinDto
                           {
                               Id = c.Id,
                               CheckinAt = c.CheckInAt.ToString("yyyy-MM-ddTHH:mm:ss"),
                               CheckoutAt = c.CheckOutAt.HasValue ? c.CheckOutAt.Value.ToString("yyyy-MM-ddTHH:mm:ss") : null,
                               Method = c.Method,
                               Status = c.Status,
                               Note = c.Note,
                               StaffId = c.VerifiedBy.HasValue ? c.VerifiedBy.Value.ToString() : null,
                               StaffName = u != null ? u.FullName : null
                           })
                           .Skip((pageIndex - 1) * pageSize)
                           .Take(pageSize)
                           .ToListAsync(cancellationToken);

        return new PagedResult<MemberCheckinDto>(items, totalCount, pageIndex, pageSize);
    }

    public async Task<PagedResult<MemberTransactionDto>> GetTransactionsPagedAsync(
        Guid memberId,
        int pageIndex,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        var query = Context.Invoices.AsNoTracking().Where(inv => inv.MemberId == memberId);
        var totalCount = await query.LongCountAsync(cancellationToken);

        var items = await (from inv in query
                           join u in Context.Users.AsNoTracking() on inv.CreatorId equals u.Id into users
                           from u in users.DefaultIfEmpty()
                           orderby inv.IssuedAt descending
                           select new MemberTransactionDto
                           {
                               Id = inv.Id,
                               InvoiceCode = inv.InvoiceNumber,
                               Type = inv.ReferenceType,
                               Amount = inv.TotalAmount,
                               Description = inv.CustomerName,
                               PaymentMethod = inv.Status,
                               CreatedAt = inv.IssuedAt.ToString("yyyy-MM-ddTHH:mm:ss"),
                               StaffName = u != null ? u.FullName : null
                           })
                           .Skip((pageIndex - 1) * pageSize)
                           .Take(pageSize)
                           .ToListAsync(cancellationToken);

        return new PagedResult<MemberTransactionDto>(items, totalCount, pageIndex, pageSize);
    }
}
