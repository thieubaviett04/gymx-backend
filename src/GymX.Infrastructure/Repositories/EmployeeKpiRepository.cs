using GymX.Application.Common.Interfaces.Repositories;
using GymX.Application.Modules.Kpis.DTOs.Response;
using GymX.Domain.Common.Models;
using GymX.Domain.Constants;
using GymX.Domain.Constants.Payroll;
using GymX.Domain.Entities.Payroll;
using GymX.Infrastructure.Persistence;
using GymX.Infrastructure.Repositories.Helpers;
using Microsoft.EntityFrameworkCore;

namespace GymX.Infrastructure.Repositories;

public class EmployeeKpiRepository(ApplicationDbContext context)
    : GenericRepository<EmployeeKpi>(context), IEmployeeKpiRepository
{
    public Task<bool> ExistsAssignmentAsync(Guid employeeId, int month, int year, CancellationToken cancellationToken = default)
        => DbSet.AnyAsync(k => k.EmployeeId == employeeId && k.Month == month && k.Year == year, cancellationToken);

    public async Task<List<Guid>> GetAssignedEmployeeIdsAsync(IEnumerable<Guid> employeeIds, int month, int year, CancellationToken cancellationToken = default)
    {
        var ids = employeeIds.ToList();
        return await DbSet
            .Where(k => ids.Contains(k.EmployeeId) && k.Month == month && k.Year == year)
            .Select(k => k.EmployeeId)
            .ToListAsync(cancellationToken);
    }

    public async Task<List<EmployeeKpi>> GetActiveByTemplateIdAsync(Guid templateId, CancellationToken cancellationToken = default)
    {
        var confirmedPeriods = await Context.PayrollPeriods.AsNoTracking()
            .Where(p => p.Status == PayrollPeriodStatus.Confirmed)
            .Select(p => new { Month = p.PeriodStart.Month, Year = p.PeriodStart.Year })
            .ToListAsync(cancellationToken);

        var allKpis = await DbSet
            .Where(k => k.KpiTemplateId == templateId)
            .ToListAsync(cancellationToken);

        return allKpis
            .Where(k => !confirmedPeriods.Any(p => p.Month == k.Month && p.Year == k.Year))
            .ToList();
    }

    public async Task<PagedResult<EmployeeKpiProgressSummaryDto>> GetKpiProgressPagedAsync(
        int month,
        int year,
        string? search,
        string? position,
        string? status,
        int pageIndex,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        var (_, _, periodStartUtc, periodEndUtc) = StaffPerformanceCalculator.GetVietnamMonthRange(month, year);

        var query = from kpi in DbSet.AsNoTracking()
                    join emp in Context.Employees.AsNoTracking() on kpi.EmployeeId equals emp.Id
                    join usr in Context.Users.AsNoTracking() on emp.UserId equals usr.Id
                    join tmpl in Context.KpiTemplates.AsNoTracking() on kpi.KpiTemplateId equals tmpl.Id
                    where kpi.Month == month && kpi.Year == year && !emp.IsDeleted
                    select new
                    {
                        Kpi = kpi,
                        Employee = emp,
                        User = usr,
                        Template = tmpl
                    };

        if (!string.IsNullOrWhiteSpace(search))
        {
            var searchKw = search.Trim();
            query = query.Where(x => EF.Functions.ILike(x.Employee.EmployeeCode, $"%{searchKw}%") ||
                                     EF.Functions.ILike(x.User.FullName, $"%{searchKw}%"));
        }

        if (!string.IsNullOrWhiteSpace(position) && position.Trim().ToUpperInvariant() != "ALL")
        {
            var filterPos = position.Trim().ToUpperInvariant();
            query = query.Where(x => x.Employee.Position == filterPos);
        }

        // Lọc theo trạng thái tính toán trước khi phân trang để đảm bảo totalRecords và số lượng mỗi trang chính xác
        var allItems = await query
            .OrderBy(x => x.Employee.EmployeeCode)
            .ToListAsync(cancellationToken);

        if (allItems.Count == 0)
        {
            return new PagedResult<EmployeeKpiProgressSummaryDto>([], 0, pageIndex, pageSize);
        }

        var empIds = allItems.Select(x => x.Employee.Id).Distinct().ToList();
        var userIds = allItems.Select(x => x.User.Id).Distinct().ToList();
        var empToUser = allItems.GroupBy(x => x.Employee.Id).ToDictionary(g => g.Key, g => g.First().User.Id);

        var trainersMap = await Context.Trainers
            .AsNoTracking()
            .Where(t => empIds.Contains(t.EmployeeId))
            .ToDictionaryAsync(t => t.EmployeeId, t => t.Id, cancellationToken);

        var trainerIdToUserId = trainersMap
            .Where(kv => empToUser.ContainsKey(kv.Key))
            .ToDictionary(kv => kv.Value, kv => empToUser[kv.Key]);

        var sessionsCountMap = await StaffPerformanceCalculator.GetCompletedPtSessionsByTrainerAsync(
            Context, trainersMap.Values.ToList(), periodStartUtc, periodEndUtc, cancellationToken);

        var revenueMap = await StaffPerformanceCalculator.GetNetSalesRevenueByUserAsync(
            Context, userIds, trainerIdToUserId, month, year, includeTrainerPackageAttribution: true, cancellationToken);

        var newMembersMap = await StaffPerformanceCalculator.GetNewMembersByUserAsync(
            Context, userIds, periodStartUtc, periodEndUtc, cancellationToken);

        var isPeriodConfirmed = await IsPeriodConfirmedAsync(month, year, cancellationToken);

        var computed = new List<EmployeeKpiProgressSummaryDto>(allItems.Count);
        foreach (var item in allItems)
        {
            trainersMap.TryGetValue(item.Employee.Id, out var trainerId);
            sessionsCountMap.TryGetValue(trainerId, out var actualSessions);
            revenueMap.TryGetValue(item.User.Id, out var actualRevenue);
            newMembersMap.TryGetValue(item.User.Id, out var actualNewMembers);

            var (sessionProgress, revenueProgress, _, overallProgress) = StaffPerformanceCalculator.CalculateKpiProgress(
                item.Kpi.TargetPtSessions, actualSessions,
                item.Kpi.TargetRevenue, actualRevenue,
                item.Kpi.TargetNewMembers, actualNewMembers);

            var calculatedStatus = ResolveKpiStatus(overallProgress, isPeriodConfirmed);

            if (!string.IsNullOrWhiteSpace(status) && !status.Trim().Equals("ALL", StringComparison.OrdinalIgnoreCase))
            {
                var filterStatus = status.Trim().ToUpperInvariant();
                if (!string.Equals(calculatedStatus, filterStatus, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }
            }

            computed.Add(new EmployeeKpiProgressSummaryDto(
                item.Kpi.Id,
                item.Employee.Id,
                item.Employee.EmployeeCode,
                item.User.FullName,
                item.Employee.Position,
                item.Template.Name,
                item.Kpi.Month,
                item.Kpi.Year,
                item.Kpi.TargetPtSessions,
                actualSessions,
                sessionProgress,
                item.Kpi.TargetRevenue,
                actualRevenue,
                revenueProgress,
                item.Kpi.TargetNewMembers,
                actualNewMembers,
                overallProgress,
                item.Kpi.TargetBonusAmount,
                calculatedStatus,
                item.Kpi.Note,
                item.Kpi.AssignedAt,
                item.User.AvatarUrl
            ));
        }

        var totalRecords = computed.Count;
        var pagedList = computed
            .Skip((pageIndex - 1) * pageSize)
            .Take(pageSize)
            .ToList();

        return new PagedResult<EmployeeKpiProgressSummaryDto>(pagedList, totalRecords, pageIndex, pageSize);
    }

    public async Task<PagedResult<EmployeeKpiProgressSummaryDto>> GetMyKpisPagedAsync(
        Guid employeeId,
        int? month,
        int? year,
        string? search,
        string? status,
        int pageIndex,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        var query = from kpi in DbSet.AsNoTracking()
                    join emp in Context.Employees.AsNoTracking() on kpi.EmployeeId equals emp.Id
                    join usr in Context.Users.AsNoTracking() on emp.UserId equals usr.Id
                    join tmpl in Context.KpiTemplates.AsNoTracking() on kpi.KpiTemplateId equals tmpl.Id
                    where kpi.EmployeeId == employeeId && !emp.IsDeleted
                    select new
                    {
                        Kpi = kpi,
                        Employee = emp,
                        User = usr,
                        Template = tmpl
                    };

        if (year.HasValue && year.Value > 2000)
        {
            query = query.Where(x => x.Kpi.Year == year.Value);
        }

        if (month.HasValue && month.Value is >= 1 and <= 12)
        {
            query = query.Where(x => x.Kpi.Month == month.Value);
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var kw = search.Trim();
            query = query.Where(x =>
                EF.Functions.ILike(x.Template.Name, $"%{kw}%") ||
                (x.Kpi.Note != null && EF.Functions.ILike(x.Kpi.Note, $"%{kw}%")));
        }

        var allRows = await query
            .OrderByDescending(x => x.Kpi.Year)
            .ThenByDescending(x => x.Kpi.Month)
            .ThenByDescending(x => x.Kpi.AssignedAt)
            .ToListAsync(cancellationToken);

        Guid? trainerId = null;
        if (allRows.Count > 0)
        {
            trainerId = await Context.Trainers
                .AsNoTracking()
                .Where(t => t.EmployeeId == employeeId)
                .Select(t => (Guid?)t.Id)
                .FirstOrDefaultAsync(cancellationToken);
        }

        var confirmedPeriods = await Context.PayrollPeriods
            .AsNoTracking()
            .Where(p => p.Status == PayrollPeriodStatus.Confirmed)
            .Select(p => new { p.PeriodStart.Month, p.PeriodStart.Year })
            .ToListAsync(cancellationToken);

        var computed = new List<EmployeeKpiProgressSummaryDto>(allRows.Count);
        foreach (var item in allRows)
        {
            var (_, _, periodStartUtc, periodEndUtc) = StaffPerformanceCalculator.GetVietnamMonthRange(item.Kpi.Month, item.Kpi.Year);

            var trainerIdToUserId = trainerId.HasValue
                ? new Dictionary<Guid, Guid> { [trainerId.Value] = item.User.Id }
                : new Dictionary<Guid, Guid>();

            var sessionsMap = trainerId.HasValue
                ? await StaffPerformanceCalculator.GetCompletedPtSessionsByTrainerAsync(
                    Context, [trainerId.Value], periodStartUtc, periodEndUtc, cancellationToken)
                : [];
            var actualSessions = trainerId.HasValue ? sessionsMap.GetValueOrDefault(trainerId.Value) : 0;

            var revenueMap = await StaffPerformanceCalculator.GetNetSalesRevenueByUserAsync(
                Context, [item.User.Id], trainerIdToUserId, item.Kpi.Month, item.Kpi.Year, includeTrainerPackageAttribution: true, cancellationToken);
            var actualRevenue = revenueMap.GetValueOrDefault(item.User.Id);

            var newMembersMap = await StaffPerformanceCalculator.GetNewMembersByUserAsync(
                Context, [item.User.Id], periodStartUtc, periodEndUtc, cancellationToken);
            var actualNewMembers = newMembersMap.GetValueOrDefault(item.User.Id);

            var (sessionProgress, revenueProgress, _, overallProgress) = StaffPerformanceCalculator.CalculateKpiProgress(
                item.Kpi.TargetPtSessions, actualSessions,
                item.Kpi.TargetRevenue, actualRevenue,
                item.Kpi.TargetNewMembers, actualNewMembers);

            var isConfirmed = confirmedPeriods.Any(p => p.Month == item.Kpi.Month && p.Year == item.Kpi.Year);
            var calculatedStatus = ResolveKpiStatus(overallProgress, isConfirmed);

            if (!string.IsNullOrWhiteSpace(status) && !status.Trim().Equals("ALL", StringComparison.OrdinalIgnoreCase))
            {
                var filterStatus = status.Trim().ToUpperInvariant();
                if (!string.Equals(calculatedStatus, filterStatus, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }
            }

            computed.Add(new EmployeeKpiProgressSummaryDto(
                item.Kpi.Id,
                item.Employee.Id,
                item.Employee.EmployeeCode,
                item.User.FullName,
                item.Employee.Position,
                item.Template.Name,
                item.Kpi.Month,
                item.Kpi.Year,
                item.Kpi.TargetPtSessions,
                actualSessions,
                sessionProgress,
                item.Kpi.TargetRevenue,
                actualRevenue,
                revenueProgress,
                item.Kpi.TargetNewMembers,
                actualNewMembers,
                overallProgress,
                item.Kpi.TargetBonusAmount,
                calculatedStatus,
                item.Kpi.Note,
                item.Kpi.AssignedAt,
                item.User.AvatarUrl));
        }

        var totalRecords = computed.Count;
        var paged = computed
            .Skip((pageIndex - 1) * pageSize)
            .Take(pageSize)
            .ToList();

        return new PagedResult<EmployeeKpiProgressSummaryDto>(paged, totalRecords, pageIndex, pageSize);
    }

    public async Task<EmployeeKpiDetailDto?> GetKpiDetailByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var item = await (from kpi in DbSet.AsNoTracking()
                          join emp in Context.Employees.AsNoTracking() on kpi.EmployeeId equals emp.Id
                          join usr in Context.Users.AsNoTracking() on emp.UserId equals usr.Id
                          join tmpl in Context.KpiTemplates.AsNoTracking() on kpi.KpiTemplateId equals tmpl.Id
                          where kpi.Id == id
                          select new { kpi, emp, usr, tmpl })
                          .FirstOrDefaultAsync(cancellationToken);

        if (item == null) return null;

        var (_, _, periodStartUtc, periodEndUtc) = StaffPerformanceCalculator.GetVietnamMonthRange(item.kpi.Month, item.kpi.Year);

        var trainer = await Context.Trainers.AsNoTracking().FirstOrDefaultAsync(t => t.EmployeeId == item.emp.Id, cancellationToken);
        var trainerIdToUserId = trainer != null
            ? new Dictionary<Guid, Guid> { [trainer.Id] = item.usr.Id }
            : new Dictionary<Guid, Guid>();

        var sessionsMap = trainer != null
            ? await StaffPerformanceCalculator.GetCompletedPtSessionsByTrainerAsync(
                Context, [trainer.Id], periodStartUtc, periodEndUtc, cancellationToken)
            : [];
        var actualSessions = trainer != null ? sessionsMap.GetValueOrDefault(trainer.Id) : 0;

        var revenueMap = await StaffPerformanceCalculator.GetNetSalesRevenueByUserAsync(
            Context, [item.usr.Id], trainerIdToUserId, item.kpi.Month, item.kpi.Year, includeTrainerPackageAttribution: true, cancellationToken);
        var actualRevenue = revenueMap.GetValueOrDefault(item.usr.Id);

        var newMembersMap = await StaffPerformanceCalculator.GetNewMembersByUserAsync(
            Context, [item.usr.Id], periodStartUtc, periodEndUtc, cancellationToken);
        var actualNewMembers = newMembersMap.GetValueOrDefault(item.usr.Id);

        var (sessionProgress, revenueProgress, _, overallProgress) = StaffPerformanceCalculator.CalculateKpiProgress(
            item.kpi.TargetPtSessions, actualSessions,
            item.kpi.TargetRevenue, actualRevenue,
            item.kpi.TargetNewMembers, actualNewMembers);

        var isConfirmed = await IsPeriodConfirmedAsync(item.kpi.Month, item.kpi.Year, cancellationToken);

        return new EmployeeKpiDetailDto(
            item.kpi.Id,
            item.emp.Id,
            item.emp.EmployeeCode,
            item.usr.FullName,
            item.emp.Position,
            item.tmpl.Id,
            item.tmpl.Name,
            item.kpi.Month,
            item.kpi.Year,
            item.kpi.TargetPtSessions,
            actualSessions,
            sessionProgress,
            item.kpi.TargetRevenue,
            actualRevenue,
            revenueProgress,
            item.kpi.TargetNewMembers,
            actualNewMembers,
            overallProgress,
            item.kpi.TargetBonusAmount,
            ResolveKpiStatus(overallProgress, isConfirmed),
            item.kpi.Note,
            item.kpi.AssignedAt,
            item.usr.AvatarUrl
        );
    }

    public async Task<MyKpiDto?> GetEmployeeKpiByPeriodAsync(Guid employeeId, int month, int year, CancellationToken cancellationToken = default)
    {
        var item = await (from kpi in DbSet.AsNoTracking()
                          join emp in Context.Employees.AsNoTracking() on kpi.EmployeeId equals emp.Id
                          join usr in Context.Users.AsNoTracking() on emp.UserId equals usr.Id
                          join tmpl in Context.KpiTemplates.AsNoTracking() on kpi.KpiTemplateId equals tmpl.Id
                          where kpi.EmployeeId == employeeId && kpi.Month == month && kpi.Year == year
                          select new { kpi, emp, usr, tmpl })
                          .FirstOrDefaultAsync(cancellationToken);

        if (item == null) return null;

        var (_, _, periodStartUtc, periodEndUtc) = StaffPerformanceCalculator.GetVietnamMonthRange(month, year);

        var trainer = await Context.Trainers.AsNoTracking().FirstOrDefaultAsync(t => t.EmployeeId == item.emp.Id, cancellationToken);
        var trainerIdToUserId = trainer != null
            ? new Dictionary<Guid, Guid> { [trainer.Id] = item.usr.Id }
            : new Dictionary<Guid, Guid>();

        var sessionsMap = trainer != null
            ? await StaffPerformanceCalculator.GetCompletedPtSessionsByTrainerAsync(
                Context, [trainer.Id], periodStartUtc, periodEndUtc, cancellationToken)
            : [];
        var actualSessions = trainer != null ? sessionsMap.GetValueOrDefault(trainer.Id) : 0;

        var revenueMap = await StaffPerformanceCalculator.GetNetSalesRevenueByUserAsync(
            Context, [item.usr.Id], trainerIdToUserId, month, year, includeTrainerPackageAttribution: true, cancellationToken);
        var actualRevenue = revenueMap.GetValueOrDefault(item.usr.Id);

        var newMembersMap = await StaffPerformanceCalculator.GetNewMembersByUserAsync(
            Context, [item.usr.Id], periodStartUtc, periodEndUtc, cancellationToken);
        var actualNewMembers = newMembersMap.GetValueOrDefault(item.usr.Id);

        var (sessionProgress, revenueProgress, _, overallProgress) = StaffPerformanceCalculator.CalculateKpiProgress(
            item.kpi.TargetPtSessions, actualSessions,
            item.kpi.TargetRevenue, actualRevenue,
            item.kpi.TargetNewMembers, actualNewMembers);

        var isConfirmed = await IsPeriodConfirmedAsync(month, year, cancellationToken);

        return new MyKpiDto(
            item.kpi.Id,
            item.tmpl.Name,
            month,
            year,
            item.kpi.TargetPtSessions,
            actualSessions,
            sessionProgress,
            item.kpi.TargetRevenue,
            actualRevenue,
            revenueProgress,
            item.kpi.TargetBonusAmount,
            overallProgress,
            ResolveKpiStatus(overallProgress, isConfirmed),
            item.kpi.Note
        );
    }

    private Task<bool> IsPeriodConfirmedAsync(int month, int year, CancellationToken cancellationToken)
    {
        var periodStart = new DateOnly(year, month, 1);
        return Context.PayrollPeriods
            .AsNoTracking()
            .AnyAsync(p => p.PeriodStart == periodStart && p.Status == PayrollPeriodStatus.Confirmed, cancellationToken);
    }

    private static string ResolveKpiStatus(decimal overallProgress, bool isPeriodConfirmed)
    {
        if (overallProgress >= 100m) return KpiStatus.Achieved;
        return isPeriodConfirmed ? KpiStatus.Failed : KpiStatus.InProgress;
    }
}
