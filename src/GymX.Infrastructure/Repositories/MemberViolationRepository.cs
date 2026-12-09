using GymX.Application.Common.Interfaces.Repositories;
using GymX.Application.Modules.MemberViolations.DTOs.Response;
using GymX.Domain.Common.Models;
using GymX.Domain.Constants;
using GymX.Domain.Entities.Members;
using GymX.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace GymX.Infrastructure.Repositories;

public class MemberViolationRepository(ApplicationDbContext context)
    : GenericRepository<MemberViolation>(context), IMemberViolationRepository
{
    public async Task<string> GenerateNextCodeAsync(DateTime date, CancellationToken cancellationToken = default)
    {
        var codePrefix = $"HVVP-{date:yyyyMMdd}-";

        var latestCode = await DbSet.AsNoTracking()
            .Where(v => v.ViolationCode.StartsWith(codePrefix))
            .OrderByDescending(v => v.ViolationCode)
            .Select(v => v.ViolationCode)
            .FirstOrDefaultAsync(cancellationToken);

        var maxSeq = 0;
        if (latestCode != null)
        {
            var parts = latestCode.Split('-');
            if (parts.Length == 3 && int.TryParse(parts[2], out var seq))
            {
                maxSeq = seq;
            }
        }

        return $"{codePrefix}{(maxSeq + 1):D4}";
    }

    public async Task<PagedResult<MemberViolationSummaryDto>> GetPagedAsync(
        string? search,
        Guid? memberId,
        string? status,
        DateTime? fromDate,
        DateTime? toDate,
        int pageIndex,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        var query = from mv in DbSet.AsNoTracking()
                    join m in Context.Members.AsNoTracking() on mv.MemberId equals m.Id
                    join mu in Context.Users.AsNoTracking() on m.UserId equals mu.Id
                    join r in Context.PenaltyRules.AsNoTracking() on mv.PenaltyRuleId equals r.Id
                    join rec in Context.Users.AsNoTracking() on mv.RecordedBy equals rec.Id into recGroup
                    from rec in recGroup.DefaultIfEmpty()
                    join rev in Context.Users.AsNoTracking() on mv.ReviewedBy equals rev.Id into revGroup
                    from rev in revGroup.DefaultIfEmpty()
                    where !m.IsDeleted
                    select new
                    {
                        mv,
                        m,
                        mu,
                        r,
                        RecordedByName = rec != null ? rec.FullName : "Hệ thống",
                        ReviewedByName = rev != null ? rev.FullName : null
                    };

        if (!string.IsNullOrWhiteSpace(search))
        {
            var kw = search.Trim();
            query = query.Where(x =>
                EF.Functions.ILike(x.mv.ViolationCode, $"%{kw}%") ||
                EF.Functions.ILike(x.m.MemberCode, $"%{kw}%") ||
                EF.Functions.ILike(x.mu.FullName, $"%{kw}%") ||
                (x.mu.PhoneNumber != null && EF.Functions.ILike(x.mu.PhoneNumber, $"%{kw}%")) ||
                EF.Functions.ILike(x.r.Name, $"%{kw}%"));
        }

        if (memberId.HasValue && memberId.Value != Guid.Empty)
        {
            query = query.Where(x => x.mv.MemberId == memberId.Value);
        }

        if (!string.IsNullOrWhiteSpace(status) && !status.Trim().Equals("ALL", StringComparison.OrdinalIgnoreCase))
        {
            var normalizedStatus = status.Trim().ToUpperInvariant();
            query = query.Where(x => x.mv.Status == normalizedStatus);
        }

        if (fromDate.HasValue)
        {
            var fromUtc = fromDate.Value.ToUniversalTime();
            query = query.Where(x => x.mv.OccurredAt >= fromUtc);
        }

        if (toDate.HasValue)
        {
            var toUtc = toDate.Value.ToUniversalTime();
            query = query.Where(x => x.mv.OccurredAt <= toUtc);
        }

        var ordered = query
            .OrderByDescending(x => x.mv.CreatedDate)
            .ThenByDescending(x => x.mv.OccurredAt);

        var totalCount = await ordered.CountAsync(cancellationToken);

        var items = await ordered
            .Skip((pageIndex - 1) * pageSize)
            .Take(pageSize)
            .Select(x => new MemberViolationSummaryDto(
                x.mv.Id,
                x.mv.ViolationCode,
                x.mv.MemberId,
                x.m.MemberCode,
                x.mu.FullName,
                x.mu.PhoneNumber,
                x.mu.AvatarUrl,
                x.m.MemberStatus,
                x.mv.PenaltyRuleId,
                x.r.RuleCode,
                x.r.Name,
                x.r.SeverityLevel,
                x.mv.FineAmount,
                x.mv.OccurredAt,
                x.mv.EvidenceUrl,
                x.mv.Note,
                x.mv.Status,
                x.mv.AppliedPolicy,
                x.mv.SuspensionDays,
                x.mv.RecordedBy,
                x.RecordedByName,
                x.mv.ReviewedAt,
                x.ReviewedByName,
                x.mv.ReviewNote,
                x.mv.CreatedDate,
                x.m.ViolationCount))
            .ToListAsync(cancellationToken);

        return new PagedResult<MemberViolationSummaryDto>(items, totalCount, pageIndex, pageSize);
    }

    public async Task<MemberViolationDetailDto?> GetDetailByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var item = await (from mv in DbSet.AsNoTracking()
                          join m in Context.Members.AsNoTracking() on mv.MemberId equals m.Id
                          join mu in Context.Users.AsNoTracking() on m.UserId equals mu.Id
                          join r in Context.PenaltyRules.AsNoTracking() on mv.PenaltyRuleId equals r.Id
                          join rec in Context.Users.AsNoTracking() on mv.RecordedBy equals rec.Id into recGroup
                          from rec in recGroup.DefaultIfEmpty()
                          join rev in Context.Users.AsNoTracking() on mv.ReviewedBy equals rev.Id into revGroup
                          from rev in revGroup.DefaultIfEmpty()
                          where mv.Id == id
                          select new MemberViolationDetailDto(
                              mv.Id,
                              mv.ViolationCode,
                              mv.MemberId,
                              m.MemberCode,
                              mu.FullName,
                              mu.PhoneNumber,
                              mu.AvatarUrl,
                              m.MemberStatus,
                              mv.PenaltyRuleId,
                              r.RuleCode,
                              r.Name,
                              r.SeverityLevel,
                              r.ViolationType,
                              mv.FineAmount,
                              mv.OccurredAt,
                              mv.EvidenceUrl,
                              mv.Note,
                              mv.Status,
                              mv.AppliedPolicy,
                              mv.SuspensionDays,
                              mv.RecordedBy,
                              rec != null ? rec.FullName : "Hệ thống",
                              mv.ReviewedBy,
                              rev != null ? rev.FullName : null,
                              mv.ReviewedAt,
                              mv.ReviewNote,
                              mv.CreatedDate,
                              m.ViolationCount))
            .FirstOrDefaultAsync(cancellationToken);

        return item;
    }

    public Task<MemberViolation?> GetLatestApprovedSuspensionByMemberIdAsync(Guid memberId, CancellationToken cancellationToken = default)
    {
        return DbSet
            .Where(memberViolation =>
                memberViolation.MemberId == memberId &&
                memberViolation.Status == MemberViolationStatus.Approved &&
                memberViolation.AppliedPolicy == MemberViolationPolicy.Suspend)
            .OrderByDescending(memberViolation => memberViolation.ReviewedAt ?? memberViolation.CreatedDate)
            .FirstOrDefaultAsync(cancellationToken);
    }
}
