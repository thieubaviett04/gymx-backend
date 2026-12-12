using GymX.Application.Common.Interfaces.Repositories;
using GymX.Application.Modules.PenaltyRules.DTOs.Response;
using GymX.Domain.Common.Models;
using GymX.Domain.Constants;
using GymX.Domain.Constants.Payroll;
using GymX.Domain.Entities.Payroll;
using GymX.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace GymX.Infrastructure.Repositories;

public class PenaltyRuleRepository(ApplicationDbContext context)
    : GenericRepository<PenaltyRule>(context), IPenaltyRuleRepository
{
    public Task<PenaltyRule?> GetByCodeAsync(string ruleCode, CancellationToken cancellationToken = default)
        => DbSet.FirstOrDefaultAsync(penaltyRule => penaltyRule.RuleCode == ruleCode && !penaltyRule.IsDeleted, cancellationToken);

    public Task<bool> ExistsCodeAsync(string ruleCode, CancellationToken cancellationToken = default)
        => DbSet.AnyAsync(penaltyRule => penaltyRule.RuleCode == ruleCode && !penaltyRule.IsDeleted, cancellationToken);

    public async Task<bool> IsRuleAppliedAsync(Guid ruleId, CancellationToken cancellationToken = default)
    {
        return await Context.Violations.AnyAsync(
                   violation => violation.PenaltyRuleId == ruleId && violation.Status != "CANCELLED",
                   cancellationToken) ||
               await Context.MemberViolations.AnyAsync(
                   memberViolation => memberViolation.PenaltyRuleId == ruleId &&
                                      memberViolation.Status != MemberViolationStatus.Rejected,
                   cancellationToken);
    }

    public async Task<int> CountViolationsAsync(Guid ruleId, CancellationToken cancellationToken = default)
    {
        var employeeViolationsCount = await Context.Violations.CountAsync(
            violation => violation.PenaltyRuleId == ruleId && violation.Status != "CANCELLED",
            cancellationToken);
        var memberViolationsCount = await Context.MemberViolations.CountAsync(
            memberViolation => memberViolation.PenaltyRuleId == ruleId &&
                               memberViolation.Status == MemberViolationStatus.Approved,
            cancellationToken);

        return employeeViolationsCount + memberViolationsCount;
    }

    public async Task<PagedResult<PenaltyRuleSummaryDto>> GetPenaltyRulesPagedAsync(
        string? search,
        string? severity,
        string? status,
        string? targetAudience,
        string? sortBy,
        int pageIndex,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        var penaltyRulesQuery = DbSet.AsNoTracking().Where(penaltyRule => !penaltyRule.IsDeleted);

        if (!string.IsNullOrWhiteSpace(search))
        {
            var searchKeyword = search.Trim();
            penaltyRulesQuery = penaltyRulesQuery.Where(penaltyRule =>
                EF.Functions.ILike(penaltyRule.RuleCode, $"%{searchKeyword}%") ||
                EF.Functions.ILike(penaltyRule.Name, $"%{searchKeyword}%"));
        }

        if (!string.IsNullOrWhiteSpace(severity) && severity.Trim().ToUpperInvariant() != "ALL")
        {
            var filterSeverity = severity.Trim().ToUpperInvariant();
            penaltyRulesQuery = penaltyRulesQuery.Where(penaltyRule => penaltyRule.SeverityLevel == filterSeverity);
        }

        if (!string.IsNullOrWhiteSpace(status) && status.Trim().ToUpperInvariant() != "ALL")
        {
            var filterStatus = status.Trim().ToUpperInvariant();
            penaltyRulesQuery = penaltyRulesQuery.Where(penaltyRule => penaltyRule.Status == filterStatus);
        }

        if (!string.IsNullOrWhiteSpace(targetAudience) && targetAudience.Trim().ToUpperInvariant() != "ALL")
        {
            var filterAudience = targetAudience.Trim().ToUpperInvariant();
            penaltyRulesQuery = penaltyRulesQuery.Where(penaltyRule => penaltyRule.ViolationType == filterAudience);
        }

        penaltyRulesQuery = sortBy?.Trim().ToLower() switch
        {
            "fine_asc" or "fine-asc" => penaltyRulesQuery.OrderBy(penaltyRule => penaltyRule.FineAmount),
            "fine_desc" or "fine-desc" => penaltyRulesQuery.OrderByDescending(penaltyRule => penaltyRule.FineAmount),
            "date_asc" or "date-asc" => penaltyRulesQuery.OrderBy(penaltyRule => penaltyRule.EffectiveFrom),
            "date_desc" or "date-desc" => penaltyRulesQuery.OrderByDescending(penaltyRule => penaltyRule.EffectiveFrom),
            _ => penaltyRulesQuery.OrderByDescending(penaltyRule => penaltyRule.CreatedDate)
        };

        var totalCount = await penaltyRulesQuery.LongCountAsync(cancellationToken);

        var today = DateOnly.FromDateTime(DateTime.UtcNow.AddHours(7));

        var penaltyRuleSummaries = await penaltyRulesQuery
            .Skip((pageIndex - 1) * pageSize)
            .Take(pageSize)
            .Select(penaltyRule => new PenaltyRuleSummaryDto
            {
                Id = penaltyRule.Id,
                RuleCode = penaltyRule.RuleCode,
                Name = penaltyRule.Name,
                ViolationType = penaltyRule.ViolationType,
                FineAmount = penaltyRule.FineAmount,
                SeverityLevel = penaltyRule.SeverityLevel,
                Status = penaltyRule.Status == PenaltyRuleStatus.Pending && penaltyRule.EffectiveDate <= today
                    ? PenaltyRuleStatus.Active
                    : penaltyRule.Status,
                EffectiveDate = penaltyRule.EffectiveDate,
                EffectiveFrom = penaltyRule.EffectiveFrom,
                Description = penaltyRule.Description,
                ViolationsCount =
                    Context.Violations.Count(violation =>
                        violation.PenaltyRuleId == penaltyRule.Id &&
                        violation.Status != "CANCELLED") +
                    Context.MemberViolations.Count(memberViolation =>
                        memberViolation.PenaltyRuleId == penaltyRule.Id &&
                        memberViolation.Status == MemberViolationStatus.Approved),
                CreatedDate = penaltyRule.CreatedDate
            })
            .ToListAsync(cancellationToken);

        return new PagedResult<PenaltyRuleSummaryDto>(penaltyRuleSummaries, totalCount, pageIndex, pageSize);
    }

    public async Task<PenaltyRuleDetailDto?> GetPenaltyRuleDetailByIdAsync(Guid ruleId, CancellationToken cancellationToken = default)
    {
        var penaltyRule = await DbSet.AsNoTracking()
            .Include(rule => rule.PreviousRule)
            .FirstOrDefaultAsync(rule => rule.Id == ruleId && !rule.IsDeleted, cancellationToken);

        if (penaltyRule is null)
        {
            return null;
        }

        var today = DateOnly.FromDateTime(DateTime.UtcNow.AddHours(7));
        var employeeViolationsCount = await Context.Violations.CountAsync(
            violation => violation.PenaltyRuleId == penaltyRule.Id && violation.Status != "CANCELLED",
            cancellationToken);
        var memberViolationsCount = await Context.MemberViolations.CountAsync(
            memberViolation => memberViolation.PenaltyRuleId == penaltyRule.Id &&
                               memberViolation.Status == MemberViolationStatus.Approved,
            cancellationToken);
        var appliedViolationsCount = employeeViolationsCount + memberViolationsCount;

        return new PenaltyRuleDetailDto
        {
            Id = penaltyRule.Id,
            RuleCode = penaltyRule.RuleCode,
            Name = penaltyRule.Name,
            ViolationType = penaltyRule.ViolationType,
            FineAmount = penaltyRule.FineAmount,
            SeverityLevel = penaltyRule.SeverityLevel,
            Status = penaltyRule.Status == PenaltyRuleStatus.Pending && penaltyRule.EffectiveDate <= today
                ? PenaltyRuleStatus.Active
                : penaltyRule.Status,
            EffectiveDate = penaltyRule.EffectiveDate,
            EffectiveFrom = penaltyRule.EffectiveFrom,
            Description = penaltyRule.Description,
            PreviousRuleId = penaltyRule.PreviousRuleId,
            PreviousRuleCode = penaltyRule.PreviousRule?.RuleCode,
            ViolationsCount = appliedViolationsCount,
            CreatedDate = penaltyRule.CreatedDate,
            LastModifiedDate = penaltyRule.LastModifiedDate
        };
    }

    public Task<List<PenaltyRuleLookupDto>> GetLookupAsync(string? targetAudience = null, CancellationToken cancellationToken = default)
        => GetLookupAsync(targetAudience, includeGeneral: true, cancellationToken);

    public async Task<List<PenaltyRuleLookupDto>> GetLookupAsync(
        string? targetAudience,
        bool includeGeneral,
        CancellationToken cancellationToken = default)
    {
        var today = DateOnly.FromDateTime(DateTime.UtcNow.AddHours(7));

        var query = DbSet
            .AsNoTracking()
            .Where(rule => !rule.IsDeleted &&
                (rule.Status == PenaltyRuleStatus.Active ||
                rule.Status == PenaltyRuleStatus.Applied ||
                (rule.Status == PenaltyRuleStatus.Pending && rule.EffectiveDate <= today)));

        if (!string.IsNullOrWhiteSpace(targetAudience) && targetAudience.Trim().ToUpperInvariant() != "ALL")
        {
            var filterAudience = targetAudience.Trim().ToUpperInvariant();
            query = query.Where(rule =>
                rule.ViolationType == filterAudience ||
                (includeGeneral && rule.ViolationType == RuleTargetAudience.General));
        }

        return await query
            .OrderBy(rule => rule.Name)
            .Select(rule => new PenaltyRuleLookupDto(
                rule.Id,
                rule.RuleCode,
                rule.Name,
                rule.FineAmount,
                rule.SeverityLevel,
                rule.ViolationType,
                rule.EffectiveDate,
                rule.Description
            ))
            .ToListAsync(cancellationToken);
    }

    public async Task<PagedResult<PenaltyRuleViolatorDto>> GetRuleViolatorsPagedAsync(
        Guid ruleId,
        int pageIndex,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        var employeeQuery =
            from violation in Context.Violations.AsNoTracking()
            join employee in Context.Employees.AsNoTracking() on violation.EmployeeId equals employee.Id
            join user in Context.Users.AsNoTracking() on employee.UserId equals user.Id
            where violation.PenaltyRuleId == ruleId && violation.Status != ViolationStatus.Cancelled
            orderby violation.OccurredAt descending, violation.CreatedDate descending
            select new PenaltyRuleViolatorDto(
                violation.Id,
                violation.ViolationCode,
                RuleTargetAudience.Staff,
                employee.Id,
                employee.EmployeeCode,
                user.FullName,
                violation.FineAmount,
                violation.OccurredAt,
                violation.Status);

        var memberQuery =
            from memberViolation in Context.MemberViolations.AsNoTracking()
            join member in Context.Members.AsNoTracking() on memberViolation.MemberId equals member.Id
            join user in Context.Users.AsNoTracking() on member.UserId equals user.Id
            where memberViolation.PenaltyRuleId == ruleId && memberViolation.Status == MemberViolationStatus.Approved
            orderby memberViolation.OccurredAt descending, memberViolation.CreatedDate descending
            select new PenaltyRuleViolatorDto(
                memberViolation.Id,
                memberViolation.ViolationCode,
                RuleTargetAudience.Member,
                member.Id,
                member.MemberCode,
                user.FullName,
                memberViolation.FineAmount,
                memberViolation.OccurredAt,
                memberViolation.Status);

        var empCount = await employeeQuery.LongCountAsync(cancellationToken);
        var memCount = await memberQuery.LongCountAsync(cancellationToken);
        var totalCount = empCount + memCount;

        var safePageIndex = Math.Max(1, pageIndex);
        var safePageSize = Math.Max(1, pageSize);
        var takeWindow = safePageIndex * safePageSize;

        var empItems = empCount > 0
            ? await employeeQuery.Take(takeWindow).ToListAsync(cancellationToken)
            : [];
        var memItems = memCount > 0
            ? await memberQuery.Take(takeWindow).ToListAsync(cancellationToken)
            : [];

        var items = empItems
            .Concat(memItems)
            .OrderByDescending(violator => violator.OccurredAt)
            .Skip((safePageIndex - 1) * safePageSize)
            .Take(safePageSize)
            .ToList();

        return new PagedResult<PenaltyRuleViolatorDto>(items, totalCount, safePageIndex, safePageSize);
    }
}
