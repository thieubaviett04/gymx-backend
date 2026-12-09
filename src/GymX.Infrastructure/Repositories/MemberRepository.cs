using GymX.Application.Common.Interfaces.Repositories;
using GymX.Application.Modules.Contracts.DTOs.Response;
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

    public Task<List<Member>> GetViolationSuspendedMembersAsync(CancellationToken cancellationToken = default)
    {
        return DbSet
            .Where(member => !member.IsDeleted && member.MemberStatus == MemberStatus.Suspended)
            .ToListAsync(cancellationToken);
    }

    public async Task<PagedResult<MemberSummaryDto>> GetMembersPagedAsync(
        string? search,
        string? status,
        int pageIndex,
        int pageSize,
        string? customerSource = null,
        string? attendanceLevel = null,
        string? debtStatus = null,
        CancellationToken cancellationToken = default)
    {
        var query = Context.Members.AsNoTracking().Where(m => !m.IsDeleted);

        if (!string.IsNullOrWhiteSpace(status))
        {
            var stat = status.Trim().ToUpperInvariant();
            query = query.Where(m => m.MemberStatus == stat);
        }

        if (!string.IsNullOrWhiteSpace(customerSource))
        {
            var src = customerSource.Trim().ToUpperInvariant();
            query = query.Where(m => m.CustomerSource == src);
        }

        if (!string.IsNullOrWhiteSpace(attendanceLevel))
        {
            var nowUtc = DateTime.UtcNow;
            var level = attendanceLevel.Trim().ToUpperInvariant();
            if (level == "NEVER_CHECKED_IN")
            {
                query = query.Where(m => !Context.MemberCheckins.Any(c => c.MemberId == m.Id));
            }
            else if (level == "ABSENT_7D" || level == "ABSENT_15D" || level == "ABSENT_30D")
            {
                var days = level == "ABSENT_7D" ? 7 : level == "ABSENT_15D" ? 15 : 30;
                var cutoff = nowUtc.AddDays(-days);
                query = query.Where(m =>
                    Context.MemberCheckins.Any(c => c.MemberId == m.Id) &&
                    Context.MemberCheckins.Where(c => c.MemberId == m.Id).Max(c => c.CheckInAt) <= cutoff);
            }
        }

        if (!string.IsNullOrWhiteSpace(debtStatus))
        {
            var debt = debtStatus.Trim().ToUpperInvariant();
            if (debt == "HAS_DEBT")
            {
                query = query.Where(m =>
                    Context.Invoices
                        .Where(i => i.MemberId == m.Id && i.Status != "PAID" && i.Status != "CANCELLED")
                        .Sum(i => i.TotalAmount) > 0);
            }
            else if (debt == "PAID")
            {
                query = query.Where(m =>
                    Context.Invoices
                        .Where(i => i.MemberId == m.Id && i.Status != "PAID" && i.Status != "CANCELLED")
                        .Sum(i => i.TotalAmount) <= 0);
            }
        }

        var combinedQuery = from m in query
            join u in Context.Users.AsNoTracking() on m.UserId equals u.Id
            join ae in Context.Employees.AsNoTracking() on m.AssignedEmployeeId equals ae.Id into assignedEmps
            from ae in assignedEmps.DefaultIfEmpty()
            join aeu in Context.Users.AsNoTracking() on ae.UserId equals aeu.Id into assignedUsers
            from aeu in assignedUsers.DefaultIfEmpty()
            select new
            {
                Member = m,
                User = u,
                AssignedEmployeeName = aeu != null ? aeu.FullName : null
            };

        if (!string.IsNullOrWhiteSpace(search))
        {
            var pattern = $"%{search.Trim()}%";
            combinedQuery = combinedQuery.Where(x =>
                EF.Functions.ILike(x.Member.MemberCode, pattern) ||
                EF.Functions.ILike(x.User.FullName, pattern) ||
                (x.User.Email != null && EF.Functions.ILike(x.User.Email, pattern)) ||
                (x.User.PhoneNumber != null && EF.Functions.ILike(x.User.PhoneNumber, pattern)) ||
                (x.Member.NationalId != null && EF.Functions.ILike(x.Member.NationalId, pattern)));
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
                x.Member.ViolationCount,
                x.Member.CurrentViolationPolicy,
                x.Member.NationalId,
                x.Member.CustomerSource,
                x.Member.AssignedEmployeeId,
                x.AssignedEmployeeName,
                x.Member.JoinDate,
                x.Member.CreatedDate,
                RemainingDebt = Context.Invoices
                    .Where(i => i.MemberId == x.Member.Id && i.Status != "PAID" && i.Status != "CANCELLED")
                    .Sum(i => (decimal?)i.TotalAmount) ?? 0m,
                LastCheckinAt = Context.MemberCheckins
                    .Where(c => c.MemberId == x.Member.Id)
                    .OrderByDescending(c => c.CheckInAt)
                    .Select(c => (DateTime?)c.CheckInAt)
                    .FirstOrDefault(),
                HasFaceEnrolled = Context.FaceData.Any(f => f.UserId == x.User.Id && f.Status == "ACTIVE" && f.ExternalFaceId != null)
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

        var todayUtc = DateTime.UtcNow.Date;
        var items = memberItems.Select(x =>
        {
            activePackageDict.TryGetValue(x.Id, out var activePkg);
            int? daysSinceLastCheckin = x.LastCheckinAt.HasValue
                ? Math.Max(0, (int)(todayUtc - x.LastCheckinAt.Value.Date).TotalDays)
                : null;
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
                NationalId = x.NationalId,
                CustomerSource = x.CustomerSource,
                AssignedEmployeeId = x.AssignedEmployeeId,
                AssignedEmployeeName = x.AssignedEmployeeName,
                RemainingDebt = Math.Max(0m, x.RemainingDebt),
                DaysSinceLastCheckin = daysSinceLastCheckin,
                HasFaceEnrolled = x.HasFaceEnrolled,
                ViolationCount = x.ViolationCount,
                CurrentViolationPolicy = x.CurrentViolationPolicy,
                NextViolationCount = x.ViolationCount + 1,
                SuggestedViolationPolicy = MemberViolationPolicy.ResolveEscalatedPolicy(x.ViolationCount),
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

        var assignedEmployeeName = raw.Member.AssignedEmployeeId.HasValue
            ? await (from e in Context.Employees.AsNoTracking()
                     join u in Context.Users.AsNoTracking() on e.UserId equals u.Id
                     where e.Id == raw.Member.AssignedEmployeeId.Value
                     select u.FullName).FirstOrDefaultAsync(cancellationToken)
            : null;

        var referredByMemberName = raw.Member.ReferredByMemberId.HasValue
            ? await (from rm in Context.Members.AsNoTracking()
                     join u in Context.Users.AsNoTracking() on rm.UserId equals u.Id
                     where rm.Id == raw.Member.ReferredByMemberId.Value
                     select u.FullName).FirstOrDefaultAsync(cancellationToken)
            : null;

        var invoiceTotals = await Context.Invoices
            .AsNoTracking()
            .Where(i => i.MemberId == memberId && i.Status != "CANCELLED")
            .GroupBy(_ => 1)
            .Select(g => new
            {
                TotalPaid = g.Where(i => i.Status == "PAID").Sum(i => i.TotalAmount),
                TotalAmount = g.Sum(i => i.TotalAmount)
            })
            .FirstOrDefaultAsync(cancellationToken);

        var hasFaceEnrolled = await Context.FaceData
            .AsNoTracking()
            .AnyAsync(f => f.UserId == raw.User.Id && f.Status == "ACTIVE" && f.ExternalFaceId != null, cancellationToken);

        DateOnly? suspendedFrom = null;
        DateOnly? suspendedUntil = null;
        if (raw.Member.MemberStatus == MemberStatus.Suspended)
        {
            var suspendedRanges = await Context.MemberPackages
                .AsNoTracking()
                .Where(mp => mp.MemberId == memberId &&
                             mp.Status == MemberPackageStatus.Suspended &&
                             mp.SuspendedReason != null &&
                             EF.Functions.ILike(mp.SuspendedReason, $"{MemberViolationPolicy.ViolationSuspendReasonPrefix}%"))
                .Select(mp => new { mp.FreezeStartDate, mp.SuspendedUntil })
                .ToListAsync(cancellationToken);

            if (suspendedRanges.Count > 0)
            {
                suspendedFrom = suspendedRanges
                    .Where(item => item.FreezeStartDate.HasValue)
                    .Select(item => item.FreezeStartDate!.Value)
                    .DefaultIfEmpty()
                    .Min();
                if (suspendedFrom == default) suspendedFrom = null;

                suspendedUntil = suspendedRanges
                    .Where(item => item.SuspendedUntil.HasValue)
                    .Select(item => item.SuspendedUntil!.Value)
                    .DefaultIfEmpty()
                    .Max();
                if (suspendedUntil == default) suspendedUntil = null;
            }

            if (!suspendedFrom.HasValue || !suspendedUntil.HasValue)
            {
                var latestSuspension = await Context.MemberViolations
                    .AsNoTracking()
                    .Where(mv => mv.MemberId == memberId &&
                                 mv.Status == MemberViolationStatus.Approved &&
                                 mv.AppliedPolicy == MemberViolationPolicy.Suspend)
                    .OrderByDescending(mv => mv.ReviewedAt ?? mv.CreatedDate)
                    .Select(mv => new { mv.ReviewedAt, mv.CreatedDate, mv.SuspensionDays })
                    .FirstOrDefaultAsync(cancellationToken);

                if (latestSuspension is not null)
                {
                    var baseUtc = latestSuspension.ReviewedAt ?? latestSuspension.CreatedDate;
                    var fromDate = DateOnly.FromDateTime(baseUtc.AddHours(7));
                    suspendedFrom ??= fromDate;
                    suspendedUntil ??= fromDate.AddDays(Math.Max(1, latestSuspension.SuspensionDays ?? 7));
                }
            }
        }

        var totalPaid = invoiceTotals?.TotalPaid ?? 0m;
        var remainingDebt = Math.Max(0m, (invoiceTotals?.TotalAmount ?? 0m) - totalPaid);
        int? daysSinceLastCheckin = lastCheckin.HasValue
            ? Math.Max(0, (int)(DateTime.UtcNow.Date - lastCheckin.Value.Date).TotalDays)
            : null;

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
            EmergencyContactRelation = raw.Member.EmergencyContactRelation,
            HealthNote = raw.Member.HealthNote,
            NationalId = raw.Member.NationalId,
            Province = raw.Member.Province,
            Ward = raw.Member.Ward,
            CustomerSource = raw.Member.CustomerSource,
            AssignedEmployeeId = raw.Member.AssignedEmployeeId,
            AssignedEmployeeName = assignedEmployeeName,
            ReferredByMemberId = raw.Member.ReferredByMemberId,
            ReferredByMemberName = referredByMemberName,
            Status = raw.Member.MemberStatus,
            JoinedAt = raw.Member.JoinDate.ToString("yyyy-MM-dd"),
            CreatedDate = raw.Member.CreatedDate,
            ActivePackage = activePkgRaw,
            TotalPaid = totalPaid,
            RemainingDebt = remainingDebt,
            TotalCheckins = totalCheckins,
            LastCheckinAt = lastCheckin.HasValue ? lastCheckin.Value.ToString("yyyy-MM-ddTHH:mm:ssZ") : null,
            DaysSinceLastCheckin = daysSinceLastCheckin,
            HasFaceEnrolled = hasFaceEnrolled,
            ViolationCount = raw.Member.ViolationCount,
            CurrentViolationPolicy = raw.Member.CurrentViolationPolicy,
            NextViolationCount = raw.Member.GetNextViolationCount(),
            SuggestedViolationPolicy = raw.Member.ResolveNextSuggestedPolicy(),
            ViolationSuspendedFrom = suspendedFrom?.ToString("yyyy-MM-dd"),
            ViolationSuspendedUntil = suspendedUntil?.ToString("yyyy-MM-dd")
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
                               CheckinAt = c.CheckInAt.ToString("yyyy-MM-ddTHH:mm:ssZ"),
                               CheckoutAt = c.CheckOutAt.HasValue ? c.CheckOutAt.Value.ToString("yyyy-MM-ddTHH:mm:ssZ") : null,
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
                               PaymentMethod = Context.Payments
                                   .Where(p => p.InvoiceId == inv.Id && p.Status == "SUCCESS")
                                   .OrderByDescending(p => p.PaidAt)
                                   .Select(p => p.Method)
                                   .FirstOrDefault() ?? "CASH",
                               CreatedAt = inv.IssuedAt.ToString("yyyy-MM-ddTHH:mm:ssZ"),
                               StaffName = u != null ? u.FullName : null
                           })
                           .Skip((pageIndex - 1) * pageSize)
                           .Take(pageSize)
                           .ToListAsync(cancellationToken);

        return new PagedResult<MemberTransactionDto>(items, totalCount, pageIndex, pageSize);
    }

    public async Task<MemberFaceDetailDto?> GetMemberFaceDetailAsync(
        Guid memberId,
        CancellationToken cancellationToken = default)
    {
        return await (
            from m in Context.Members.AsNoTracking()
            join u in Context.Users.AsNoTracking() on m.UserId equals u.Id into userGroup
            from u in userGroup.DefaultIfEmpty()
            join f in Context.FaceData.AsNoTracking() on m.UserId equals f.UserId into faceGroup
            from f in faceGroup.DefaultIfEmpty()
            join enroller in Context.Users.AsNoTracking() on (f != null ? f.EnrolledBy : (Guid?)null) equals enroller.Id into enrollerGroup
            from enroller in enrollerGroup.DefaultIfEmpty()
            where m.Id == memberId && !m.IsDeleted
            select new MemberFaceDetailDto
            {
                MemberId = m.Id,
                UserId = m.UserId,
                MemberCode = m.MemberCode,
                FullName = u != null ? u.FullName : string.Empty,
                HasFaceEnrolled = f != null && f.Status == GymX.Domain.Constants.Identity.FaceDataStatus.Active,
                Status = f != null ? f.Status : "NOT_ENROLLED",
                Provider = f != null ? f.Provider : null,
                ExternalFaceId = f != null ? f.ExternalFaceId : null,
                EnrolledAt = f != null ? f.EnrolledAt : (DateTime?)null,
                EnrolledBy = f != null ? f.EnrolledBy : (Guid?)null,
                EnrolledByName = enroller != null ? enroller.FullName : null,
                UpdatedAt = f != null ? (f.LastModifiedDate ?? f.EnrolledAt) : (DateTime?)null
            })
            .FirstOrDefaultAsync(cancellationToken);
    }
}
