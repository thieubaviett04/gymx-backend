using GymX.Application.Common.Interfaces.Repositories;
using GymX.Application.Modules.Payroll.DTOs.Response;
using GymX.Domain.Common.Models;
using GymX.Domain.Constants;
using GymX.Domain.Constants.Finance;
using GymX.Domain.Constants.Payroll;
using GymX.Domain.Entities.Payroll;
using GymX.Domain.Errors;
using GymX.Infrastructure.Persistence;
using GymX.Infrastructure.Repositories.Helpers;
using Microsoft.EntityFrameworkCore;

namespace GymX.Infrastructure.Repositories;

public class PayrollRepository(ApplicationDbContext context)
    : GenericRepository<PayrollPeriod>(context), IPayrollRepository
{
    public async Task<Result<PayrollPeriodDetailDto>> CalculatePayrollAsync(int month, int year, CancellationToken cancellationToken = default)
    {
        var (periodStart, periodEnd, periodStartUtc, periodEndUtc) =
            StaffPerformanceCalculator.GetVietnamMonthRange(month, year);

        var existingPeriod = await GetPeriodByDateRangeAsync(periodStart, periodEnd, cancellationToken);
        if (existingPeriod != null && existingPeriod.Status == PayrollPeriodStatus.Confirmed)
        {
            return Result.Failure<PayrollPeriodDetailDto>(PayrollErrors.PeriodAlreadyConfirmed);
        }

        // Lấy nhân viên đang hoạt động + nhân viên đã nghỉ giữa tháng nhưng vẫn có chấm công / dạy PT / vi phạm / thưởng trong kỳ
        var attendanceEmpIds = await (from att in Context.EmployeeAttendanceRecords.AsNoTracking()
                                      join sch in Context.EmployeeWorkSchedules.AsNoTracking() on att.WorkScheduleId equals sch.Id
                                      where sch.WorkDate >= periodStart && sch.WorkDate <= periodEnd && att.CheckInAt != null
                                      select sch.EmployeeId)
            .Distinct()
            .ToListAsync(cancellationToken);

        var violationEmpIds = await Context.Violations.AsNoTracking()
            .Where(v => v.Status == ViolationStatus.Confirmed && v.OccurredAt >= periodStartUtc && v.OccurredAt <= periodEndUtc)
            .Select(v => v.EmployeeId)
            .Distinct()
            .ToListAsync(cancellationToken);

        var bonusEmpIds = await Context.PayrollBonuses.AsNoTracking()
            .Where(b => b.Month == month && b.Year == year)
            .Select(b => b.EmployeeId)
            .Distinct()
            .ToListAsync(cancellationToken);

        var ptEmpIds = await (from s in Context.TrainingSessions.AsNoTracking()
                              join t in Context.Trainers.AsNoTracking() on s.TrainerId equals t.Id
                              where s.StartAt >= periodStartUtc &&
                                    s.StartAt <= periodEndUtc &&
                                    s.Status == TrainingSessionStatus.Completed
                              select t.EmployeeId)
            .Distinct()
            .ToListAsync(cancellationToken);

        var activityEmpIds = attendanceEmpIds
            .Concat(violationEmpIds)
            .Concat(bonusEmpIds)
            .Concat(ptEmpIds)
            .Distinct()
            .ToList();

        var eligibleEmployees = await Context.Employees
            .AsNoTracking()
            .Where(e => !e.IsDeleted &&
                        (e.EmploymentStatus == EmployeeStatus.Active || activityEmpIds.Contains(e.Id)))
            .ToListAsync(cancellationToken);

        if (eligibleEmployees.Count == 0)
        {
            return Result.Failure<PayrollPeriodDetailDto>(PayrollErrors.NoActiveEmployeesFound);
        }

        var defaultFormula = await Context.SalaryFormulas
            .Where(f => f.Status == EmployeeStatus.Active &&
                        f.TargetRole != "ALL" &&
                        f.EffectiveDate <= periodEnd)
            .OrderByDescending(f => f.EffectiveDate)
            .ThenByDescending(f => f.CreatedDate)
            .FirstOrDefaultAsync(cancellationToken);

        if (defaultFormula == null)
        {
            return Result.Failure<PayrollPeriodDetailDto>(PayrollErrors.NoActiveFormulaFound("Huấn luyện viên / Lễ tân"));
        }

        PayrollPeriod period;
        if (existingPeriod == null)
        {
            period = PayrollPeriod.Create(periodStart, periodEnd, defaultFormula.Id);
            await Context.PayrollPeriods.AddAsync(period, cancellationToken);
        }
        else
        {
            period = existingPeriod;
            period.UpdateSalaryFormula(defaultFormula.Id);
        }

        var existingPayslips = existingPeriod != null
            ? await Context.Payslips
                .Where(ps => ps.PayrollPeriodId == period.Id)
                .ToListAsync(cancellationToken)
            : [];

        var existingPayslipsMap = existingPayslips.ToDictionary(ps => ps.EmployeeId);

        // Xóa phiếu lương nháp thừa nếu nhân viên đã bị xóa mềm và không còn trong danh sách tính lương
        var eligibleEmployeeIdSet = eligibleEmployees.Select(e => e.Id).ToHashSet();
        var stalePayslips = existingPayslips.Where(ps => !eligibleEmployeeIdSet.Contains(ps.EmployeeId)).ToList();
        if (stalePayslips.Count > 0)
        {
            Context.Payslips.RemoveRange(stalePayslips);
        }

        var attendanceRecords = await (from att in Context.EmployeeAttendanceRecords.AsNoTracking()
                                       join sch in Context.EmployeeWorkSchedules.AsNoTracking() on att.WorkScheduleId equals sch.Id
                                       where sch.WorkDate >= periodStart &&
                                             sch.WorkDate <= periodEnd &&
                                             (sch.Status == ScheduleStatus.Approved || sch.Status == ScheduleStatus.Completed) &&
                                             att.Status != AttendanceStatus.Absent
                                       select new
                                       {
                                           sch.EmployeeId,
                                           sch.WorkDate,
                                           att.CheckInAt,
                                           att.CheckOutAt,
                                           att.LateMinutes,
                                           att.EarlyLeaveMinutes
                                       }).ToListAsync(cancellationToken);

        var attendanceStatsMap = attendanceRecords
            .GroupBy(a => a.EmployeeId)
            .ToDictionary(
                g => g.Key,
                g =>
                {
                    var attended = g.Where(x => x.CheckInAt != null).ToList();

                    return new
                    {
                        LateCount = g.Count(x => x.LateMinutes > 0),
                        EarlyLeaveCount = g.Count(x => x.EarlyLeaveMinutes > 0),
                        AttendedShifts = attended.Count
                    };
                });

        var employeeIds = eligibleEmployees.Select(e => e.Id).ToList();
        var employeeToUserMap = eligibleEmployees.ToDictionary(e => e.Id, e => e.UserId);
        var trainersMap = await Context.Trainers
            .AsNoTracking()
            .Where(t => employeeIds.Contains(t.EmployeeId))
            .ToDictionaryAsync(t => t.EmployeeId, t => t.Id, cancellationToken);

        var trainerIds = trainersMap.Values.ToList();
        var trainerIdToUserId = trainersMap
            .Where(kv => employeeToUserMap.ContainsKey(kv.Key))
            .ToDictionary(kv => kv.Value, kv => employeeToUserMap[kv.Key]);

        var completedSessionStatsMap = await StaffPerformanceCalculator.GetCompletedPtSessionStatsByTrainerAsync(
            Context, trainerIds, periodStartUtc, periodEndUtc, cancellationToken);
        var completedSessionsMap = completedSessionStatsMap.ToDictionary(kv => kv.Key, kv => kv.Value.Count);

        var violationsMap = await Context.Violations
            .AsNoTracking()
            .Where(v => v.Status == ViolationStatus.Confirmed &&
                        v.OccurredAt >= periodStartUtc &&
                        v.OccurredAt <= periodEndUtc)
            .GroupBy(v => v.EmployeeId)
            .Select(g => new { EmployeeId = g.Key, TotalFine = g.Sum(v => v.FineAmount) })
            .ToDictionaryAsync(x => x.EmployeeId, x => x.TotalFine, cancellationToken);

        var employeeUserIds = eligibleEmployees.Select(e => e.UserId).Distinct().ToList();

        // Doanh số tính hoa hồng (không cộng trùng cho Trainer khi lễ tân/sales bán gói; trừ hoàn tiền hủy, bỏ phí phạt hủy)
        var salesRevenueMap = await StaffPerformanceCalculator.GetNetSalesRevenueByUserAsync(
            Context, employeeUserIds, trainerIdToUserId, month, year, includeTrainerPackageAttribution: false, cancellationToken);

        // Doanh số & hội viên mới dùng cho xét KPI (khớp 100% với EmployeeKpiRepository)
        var kpiRevenueMap = await StaffPerformanceCalculator.GetNetSalesRevenueByUserAsync(
            Context, employeeUserIds, trainerIdToUserId, month, year, includeTrainerPackageAttribution: true, cancellationToken);

        var newMembersMap = await StaffPerformanceCalculator.GetNewMembersByUserAsync(
            Context, employeeUserIds, periodStartUtc, periodEndUtc, cancellationToken);

        var roleFormulas = await Context.SalaryFormulas
            .AsNoTracking()
            .Where(f => f.Status == EmployeeStatus.Active && f.EffectiveDate <= periodEnd)
            .OrderByDescending(f => f.EffectiveDate)
            .ThenByDescending(f => f.CreatedDate)
            .ToListAsync(cancellationToken);

        // Tải tất cả khoản thưởng hiện có của kỳ và gán PayrollPeriodId để đồng bộ trạng thái
        var periodBonuses = await Context.PayrollBonuses
            .Where(b => b.Month == month && b.Year == year)
            .ToListAsync(cancellationToken);

        foreach (var existingBonus in periodBonuses)
        {
            if (existingBonus.PayrollPeriodId != period.Id)
            {
                existingBonus.AssignPayrollPeriod(period.Id);
            }
        }

        // Tự động đánh giá KPI tháng và sinh thưởng KPI nếu nhân viên đạt >= 100% mà chưa có bản ghi thưởng KPI
        var periodKpis = await Context.EmployeeKpis
            .Where(k => k.Month == month && k.Year == year && employeeIds.Contains(k.EmployeeId))
            .ToListAsync(cancellationToken);

        var periodKpisMap = periodKpis.ToDictionary(k => k.EmployeeId);
        foreach (var employee in eligibleEmployees)
        {
            if (!periodKpisMap.TryGetValue(employee.Id, out var kpi)) continue;

            trainersMap.TryGetValue(employee.Id, out var kpiTrainerId);
            completedSessionsMap.TryGetValue(kpiTrainerId, out var actualSessions);
            kpiRevenueMap.TryGetValue(employee.UserId, out var actualKpiRevenue);
            newMembersMap.TryGetValue(employee.UserId, out var actualNewMembers);

            var (_, _, _, overallProgress) = StaffPerformanceCalculator.CalculateKpiProgress(
                kpi.TargetPtSessions, actualSessions,
                kpi.TargetRevenue, actualKpiRevenue,
                kpi.TargetNewMembers, actualNewMembers);

            var achieved = overallProgress >= 100m;
            kpi.UpdateStatus(achieved ? KpiStatus.Achieved : KpiStatus.InProgress);

            if (achieved && kpi.TargetBonusAmount > 0m)
            {
                var hasKpiBonusRecord = periodBonuses.Any(b =>
                    b.EmployeeId == employee.Id &&
                    string.Equals(PayrollBonusTypes.Normalize(b.BonusType), PayrollBonusTypes.Kpi, StringComparison.OrdinalIgnoreCase));

                if (!hasKpiBonusRecord)
                {
                    var autoKpiBonus = PayrollBonus.Create(
                        employee.Id,
                        month,
                        year,
                        PayrollBonusTypes.Kpi,
                        kpi.TargetBonusAmount,
                        period.Id);
                    await Context.PayrollBonuses.AddAsync(autoKpiBonus, cancellationToken);
                    periodBonuses.Add(autoKpiBonus);
                }
            }
        }

        var bonusesMap = periodBonuses
            .GroupBy(b => b.EmployeeId)
            .ToDictionary(g => g.Key, g => g.Sum(b => b.Amount));

        foreach (var employee in eligibleEmployees)
        {
            var roleFormula = roleFormulas.FirstOrDefault(f =>
                string.Equals(f.TargetRole, employee.Position, StringComparison.OrdinalIgnoreCase));
            var formula = roleFormula ?? defaultFormula;

            attendanceStatsMap.TryGetValue(employee.Id, out var attendanceStats);

            var lateCount = attendanceStats?.LateCount ?? 0;
            var earlyLeaveCount = attendanceStats?.EarlyLeaveCount ?? 0;

            const string unitName = "ca";

            // Thống nhất 1 hình thức lương theo ca: mọi ca đã duyệt có chấm công (ca đăng ký + ca bổ sung) đều nhân thẳng đơn giá/ca
            var workedUnits = attendanceStats?.AttendedShifts ?? 0;

            var ptSessionsCount = 0;
            var ptSessionRevenue = 0m;
            if (trainersMap.TryGetValue(employee.Id, out var trainerId) &&
                completedSessionStatsMap.TryGetValue(trainerId, out var ptStats))
            {
                ptSessionsCount = ptStats.Count;
                ptSessionRevenue = ptStats.TotalSessionRevenue;
            }

            salesRevenueMap.TryGetValue(employee.UserId, out var salesRevenue);

            var (calculatedBaseSalary, ptSharePercent, teachingAmount, commissionAmount) = ComputeSalaryBreakdown(
                employee.BaseSalaryRate,
                workedUnits,
                ptSessionRevenue,
                salesRevenue,
                formula);

            var bonusAmount = teachingAmount + commissionAmount;

            violationsMap.TryGetValue(employee.Id, out var penaltyAmount);

            bonusesMap.TryGetValue(employee.Id, out var periodBonusAmount);
            existingPayslipsMap.TryGetValue(employee.Id, out var existingPayslip);
            var kpiBonusAmount = periodBonusAmount;

            var note = $"Công thức: {formula.Name}. Lương cứng: {calculatedBaseSalary:N0} ₫ ({workedUnits}/{formula.StandardWorkDays} {unitName}). Tiền dạy PT: {teachingAmount:N0} ₫ ({ptSessionsCount} buổi · {ptSharePercent}% của {ptSessionRevenue:N0} ₫). Hoa hồng bán: {commissionAmount:N0} ₫ ({formula.SalesCommissionPercent}% của {salesRevenue:N0} ₫). Thưởng KPI/Lễ: {kpiBonusAmount:N0} ₫. Phạt: -{penaltyAmount:N0} ₫.";

            if (existingPayslip != null)
            {
                existingPayslip.UpdateCalculatedSalary(
                    calculatedBaseSalary,
                    workedUnits,
                    lateCount,
                    earlyLeaveCount,
                    bonusAmount,
                    penaltyAmount,
                    ptSessionsCount,
                    teachingAmount,
                    salesRevenue,
                    commissionAmount,
                    kpiBonusAmount,
                    note);
            }
            else
            {
                var newPayslip = Payslip.Create(
                    period.Id,
                    employee.Id,
                    calculatedBaseSalary,
                    workedUnits,
                    lateCount,
                    earlyLeaveCount,
                    bonusAmount,
                    penaltyAmount,
                    ptSessionsCount,
                    teachingAmount,
                    salesRevenue,
                    commissionAmount,
                    kpiBonusAmount,
                    note);

                await Context.Payslips.AddAsync(newPayslip, cancellationToken);
            }
        }

        period.MarkAsCalculated();

        await Context.SaveChangesAsync(cancellationToken);

        var periodDetail = await GetPayrollPeriodDetailByIdAsync(period.Id, cancellationToken);
        if (periodDetail == null)
        {
            return Result.Failure<PayrollPeriodDetailDto>(PayrollErrors.PeriodNotFound(period.Id));
        }

        return Result.Success(periodDetail);
    }

    public async Task<PayrollPeriod?> GetPeriodByDateRangeAsync(DateOnly periodStart, DateOnly periodEnd, CancellationToken cancellationToken = default)
    {
        return await Context.PayrollPeriods
            .FirstOrDefaultAsync(p => p.PeriodStart == periodStart && p.PeriodEnd == periodEnd, cancellationToken);
    }

    public async Task<PagedResult<PayrollPeriodSummaryDto>> GetPayrollPeriodsPagedAsync(
        int? year,
        string? status,
        int pageIndex,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        var periodQuery = from period in Context.PayrollPeriods.AsNoTracking()
                          join formula in Context.SalaryFormulas.AsNoTracking() on period.SalaryFormulaId equals formula.Id
                          join confirmedUser in Context.Users.AsNoTracking() on period.ConfirmedBy equals confirmedUser.Id into confirmedUsers
                          from confirmedUser in confirmedUsers.DefaultIfEmpty()
                          select new
                          {
                              Period = period,
                              Formula = formula,
                              ConfirmedUserName = confirmedUser != null ? confirmedUser.FullName : null
                          };

        if (year.HasValue && year.Value > 2000)
        {
            periodQuery = periodQuery.Where(item => item.Period.PeriodStart.Year == year.Value);
        }

        if (!string.IsNullOrWhiteSpace(status))
        {
            var normalizedStatus = status.Trim().ToUpperInvariant();
            periodQuery = periodQuery.Where(item => item.Period.Status == normalizedStatus);
        }

        var orderedQuery = periodQuery.OrderByDescending(item => item.Period.PeriodStart);

        var totalCount = await orderedQuery.CountAsync(cancellationToken);

        var pagedItems = await orderedQuery
            .Skip((pageIndex - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        var periodIds = pagedItems.Select(x => x.Period.Id).ToList();

        var payslipStats = await Context.Payslips.AsNoTracking()
            .Where(ps => periodIds.Contains(ps.PayrollPeriodId))
            .GroupBy(ps => ps.PayrollPeriodId)
            .Select(g => new
            {
                PeriodId = g.Key,
                TotalSalary = g.Sum(ps => ps.TotalSalary),
                TotalBaseSalary = g.Sum(ps => ps.BaseSalary),
                TotalPtAmount = g.Sum(ps => ps.PtTeachingAmount),
                TotalCommissionAmount = g.Sum(ps => ps.CommissionAmount),
                TotalKpiBonusAmount = g.Sum(ps => ps.KpiBonusAmount),
                TotalPenaltyAmount = g.Sum(ps => ps.PenaltyAmount),
                TotalEmployees = g.Count()
            })
            .ToDictionaryAsync(x => x.PeriodId, cancellationToken);

        var items = pagedItems.Select(item =>
        {
            payslipStats.TryGetValue(item.Period.Id, out var stats);
            return new PayrollPeriodSummaryDto
            {
                Id = item.Period.Id,
                PeriodStart = item.Period.PeriodStart,
                PeriodEnd = item.Period.PeriodEnd,
                SalaryFormulaId = item.Period.SalaryFormulaId,
                SalaryFormulaName = item.Formula.Name,
                Status = item.Period.Status,
                TotalSalary = stats?.TotalSalary ?? 0m,
                TotalBaseSalary = stats?.TotalBaseSalary ?? 0m,
                TotalPtAmount = stats?.TotalPtAmount ?? 0m,
                TotalCommissionAmount = stats?.TotalCommissionAmount ?? 0m,
                TotalKpiBonusAmount = stats?.TotalKpiBonusAmount ?? 0m,
                TotalPenaltyAmount = stats?.TotalPenaltyAmount ?? 0m,
                TotalEmployees = stats?.TotalEmployees ?? 0,
                CalculatedAt = item.Period.CalculatedAt,
                ConfirmedAt = item.Period.ConfirmedAt,
                ConfirmedByName = item.ConfirmedUserName
            };
        }).ToList();

        return new PagedResult<PayrollPeriodSummaryDto>(items, totalCount, pageIndex, pageSize);
    }

    public async Task<PayrollPeriodDetailDto?> GetPayrollPeriodDetailByIdAsync(Guid periodId, CancellationToken cancellationToken = default)
    {
        var periodQuery = from period in Context.PayrollPeriods.AsNoTracking()
                          where period.Id == periodId
                          join formula in Context.SalaryFormulas.AsNoTracking() on period.SalaryFormulaId equals formula.Id
                          join confirmedUser in Context.Users.AsNoTracking() on period.ConfirmedBy equals confirmedUser.Id into confirmedUsers
                          from confirmedUser in confirmedUsers.DefaultIfEmpty()
                          select new
                          {
                              Period = period,
                              Formula = formula,
                              ConfirmedUserName = confirmedUser != null ? confirmedUser.FullName : null
                          };

        var periodRecord = await periodQuery.FirstOrDefaultAsync(cancellationToken);
        if (periodRecord == null)
        {
            return null;
        }

        var payslips = await (from ps in Context.Payslips.AsNoTracking()
                              where ps.PayrollPeriodId == periodId
                              join emp in Context.Employees.AsNoTracking() on ps.EmployeeId equals emp.Id
                              join user in Context.Users.AsNoTracking() on emp.UserId equals user.Id
                              orderby user.FullName
                              select new PayslipSummaryDto
                              {
                                  Id = ps.Id,
                                  PayrollPeriodId = ps.PayrollPeriodId,
                                  PeriodMonth = periodRecord.Period.PeriodStart.Month,
                                  PeriodYear = periodRecord.Period.PeriodStart.Year,
                                  EmployeeId = ps.EmployeeId,
                                  EmployeeCode = emp.EmployeeCode,
                                  EmployeeName = user.FullName,
                                  EmployeeAvatarUrl = user.AvatarUrl,
                                  Position = emp.Position,
                                  BaseSalary = ps.BaseSalary,
                                  WorkedShifts = ps.WorkedShifts,
                                  LateCount = ps.LateCount,
                                  EarlyLeaveCount = ps.EarlyLeaveCount,
                                  BonusAmount = ps.BonusAmount,
                                  PenaltyAmount = ps.PenaltyAmount,
                                  TotalSalary = ps.TotalSalary,
                                  Status = ps.Status,
                                  GeneratedAt = ps.GeneratedAt,
                                  PtSessionsCount = ps.PtSessionsCount,
                                  PtTeachingAmount = ps.PtTeachingAmount,
                                  SalesRevenue = ps.SalesRevenue,
                                  CommissionAmount = ps.CommissionAmount,
                                  KpiBonusAmount = ps.KpiBonusAmount
                              }).ToListAsync(cancellationToken);

        return new PayrollPeriodDetailDto
        {
            Id = periodRecord.Period.Id,
            PeriodStart = periodRecord.Period.PeriodStart,
            PeriodEnd = periodRecord.Period.PeriodEnd,
            SalaryFormulaId = periodRecord.Period.SalaryFormulaId,
            SalaryFormulaName = periodRecord.Formula.Name,
            Status = periodRecord.Period.Status,
            TotalSalary = payslips.Sum(ps => ps.TotalSalary),
            TotalBaseSalary = payslips.Sum(ps => ps.BaseSalary),
            TotalPtAmount = payslips.Sum(ps => ps.PtTeachingAmount),
            TotalCommissionAmount = payslips.Sum(ps => ps.CommissionAmount),
            TotalKpiBonusAmount = payslips.Sum(ps => ps.KpiBonusAmount),
            TotalPenaltyAmount = payslips.Sum(ps => ps.PenaltyAmount),
            TotalEmployees = payslips.Count,
            CalculatedAt = periodRecord.Period.CalculatedAt,
            ConfirmedAt = periodRecord.Period.ConfirmedAt,
            ConfirmedByName = periodRecord.ConfirmedUserName,
            Payslips = payslips
        };
    }

    public async Task<PagedResult<PayslipSummaryDto>> GetPayslipsPagedAsync(
        Guid? periodId,
        Guid? employeeId,
        string? status,
        int pageIndex,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        var payslipQuery = from ps in Context.Payslips.AsNoTracking()
                           join period in Context.PayrollPeriods.AsNoTracking() on ps.PayrollPeriodId equals period.Id
                           join emp in Context.Employees.AsNoTracking() on ps.EmployeeId equals emp.Id
                           join user in Context.Users.AsNoTracking() on emp.UserId equals user.Id
                           select new
                           {
                               Payslip = ps,
                               Period = period,
                               Employee = emp,
                               User = user
                           };

        if (periodId.HasValue && periodId.Value != Guid.Empty)
        {
            payslipQuery = payslipQuery.Where(item => item.Payslip.PayrollPeriodId == periodId.Value);
        }

        if (employeeId.HasValue && employeeId.Value != Guid.Empty)
        {
            payslipQuery = payslipQuery.Where(item => item.Payslip.EmployeeId == employeeId.Value);
        }

        if (!string.IsNullOrWhiteSpace(status))
        {
            var normalizedStatus = status.Trim().ToUpperInvariant();
            payslipQuery = payslipQuery.Where(item => item.Payslip.Status == normalizedStatus);
        }

        var orderedQuery = payslipQuery.OrderBy(item => item.User.FullName);

        var totalCount = await orderedQuery.CountAsync(cancellationToken);

        var items = await orderedQuery
            .Skip((pageIndex - 1) * pageSize)
            .Take(pageSize)
            .Select(item => new PayslipSummaryDto
            {
                Id = item.Payslip.Id,
                PayrollPeriodId = item.Payslip.PayrollPeriodId,
                PeriodMonth = item.Period.PeriodStart.Month,
                PeriodYear = item.Period.PeriodStart.Year,
                EmployeeId = item.Payslip.EmployeeId,
                EmployeeCode = item.Employee.EmployeeCode,
                EmployeeName = item.User.FullName,
                EmployeeAvatarUrl = item.User.AvatarUrl,
                Position = item.Employee.Position,
                BaseSalary = item.Payslip.BaseSalary,
                WorkedShifts = item.Payslip.WorkedShifts,
                LateCount = item.Payslip.LateCount,
                EarlyLeaveCount = item.Payslip.EarlyLeaveCount,
                BonusAmount = item.Payslip.BonusAmount,
                PenaltyAmount = item.Payslip.PenaltyAmount,
                TotalSalary = item.Payslip.TotalSalary,
                Status = item.Payslip.Status,
                GeneratedAt = item.Payslip.GeneratedAt,
                PtSessionsCount = item.Payslip.PtSessionsCount,
                PtTeachingAmount = item.Payslip.PtTeachingAmount,
                SalesRevenue = item.Payslip.SalesRevenue,
                CommissionAmount = item.Payslip.CommissionAmount,
                KpiBonusAmount = item.Payslip.KpiBonusAmount
            })
            .ToListAsync(cancellationToken);

        return new PagedResult<PayslipSummaryDto>(items, totalCount, pageIndex, pageSize);
    }

    public async Task<PayslipDetailDto?> GetPayslipDetailByIdAsync(Guid payslipId, CancellationToken cancellationToken = default)
    {
        var payslipQuery = from ps in Context.Payslips.AsNoTracking()
                           where ps.Id == payslipId
                           join emp in Context.Employees.AsNoTracking() on ps.EmployeeId equals emp.Id
                           join user in Context.Users.AsNoTracking() on emp.UserId equals user.Id
                           join period in Context.PayrollPeriods.AsNoTracking() on ps.PayrollPeriodId equals period.Id
                           select new PayslipDetailDto
                           {
                               Id = ps.Id,
                               PayrollPeriodId = ps.PayrollPeriodId,
                               PeriodMonth = period.PeriodStart.Month,
                               PeriodYear = period.PeriodStart.Year,
                               EmployeeId = ps.EmployeeId,
                               EmployeeCode = emp.EmployeeCode,
                               EmployeeName = user.FullName,
                               EmployeeAvatarUrl = user.AvatarUrl,
                               Position = emp.Position,
                               BaseSalary = ps.BaseSalary,
                               WorkedShifts = ps.WorkedShifts,
                               LateCount = ps.LateCount,
                               EarlyLeaveCount = ps.EarlyLeaveCount,
                               BonusAmount = ps.BonusAmount,
                               PenaltyAmount = ps.PenaltyAmount,
                               TotalSalary = ps.TotalSalary,
                               Status = ps.Status,
                               Note = ps.Note,
                               GeneratedAt = ps.GeneratedAt,
                               PtSessionsCount = ps.PtSessionsCount,
                               PtTeachingAmount = ps.PtTeachingAmount,
                               SalesRevenue = ps.SalesRevenue,
                               CommissionAmount = ps.CommissionAmount,
                               KpiBonusAmount = ps.KpiBonusAmount
                           };

        return await payslipQuery.FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<IReadOnlyCollection<PayslipSummaryDto>> GetMyPayslipsAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var employee = await Context.Employees.AsNoTracking()
            .FirstOrDefaultAsync(e => e.UserId == userId && !e.IsDeleted, cancellationToken);

        if (employee == null)
        {
            return [];
        }

        var payslips = await (from ps in Context.Payslips.AsNoTracking()
                              where ps.EmployeeId == employee.Id &&
                                    (ps.Status == PayslipStatus.Finalized || ps.Status == PayslipStatus.Adjusting)
                              join period in Context.PayrollPeriods.AsNoTracking() on ps.PayrollPeriodId equals period.Id
                              join user in Context.Users.AsNoTracking() on employee.UserId equals user.Id
                              orderby period.PeriodStart descending, ps.GeneratedAt descending
                              select new PayslipSummaryDto
                              {
                                  Id = ps.Id,
                                  PayrollPeriodId = ps.PayrollPeriodId,
                                  PeriodMonth = period.PeriodStart.Month,
                                  PeriodYear = period.PeriodStart.Year,
                                  EmployeeId = ps.EmployeeId,
                                  EmployeeCode = employee.EmployeeCode,
                                  EmployeeName = user.FullName,
                                  EmployeeAvatarUrl = user.AvatarUrl,
                                  Position = employee.Position,
                                  BaseSalary = ps.BaseSalary,
                                  WorkedShifts = ps.WorkedShifts,
                                  LateCount = ps.LateCount,
                                  EarlyLeaveCount = ps.EarlyLeaveCount,
                                  BonusAmount = ps.BonusAmount,
                                  PenaltyAmount = ps.PenaltyAmount,
                                  TotalSalary = ps.TotalSalary,
                                  Status = ps.Status,
                                  GeneratedAt = ps.GeneratedAt,
                                  PtSessionsCount = ps.PtSessionsCount,
                                  PtTeachingAmount = ps.PtTeachingAmount,
                                  SalesRevenue = ps.SalesRevenue,
                                  CommissionAmount = ps.CommissionAmount,
                                  KpiBonusAmount = ps.KpiBonusAmount
                              }).ToListAsync(cancellationToken);

        return payslips;
    }

    public async Task<List<Payslip>> GetPayslipsByPeriodIdAsync(Guid periodId, CancellationToken cancellationToken = default)
    {
        return await Context.Payslips
            .Where(ps => ps.PayrollPeriodId == periodId)
            .ToListAsync(cancellationToken);
    }

    public async Task<Result<PayslipDetailDto>> AdjustPayslipKpiBonusAsync(
        Guid payslipId,
        decimal kpiBonusAmount,
        string? note,
        CancellationToken cancellationToken = default)
    {
        var payslip = await Context.Payslips
            .FirstOrDefaultAsync(ps => ps.Id == payslipId, cancellationToken);

        if (payslip == null)
        {
            return Result.Failure<PayslipDetailDto>(PayrollErrors.PayslipNotFound(payslipId));
        }

        var period = await Context.PayrollPeriods
            .FirstOrDefaultAsync(p => p.Id == payslip.PayrollPeriodId, cancellationToken);

        if (period == null)
        {
            return Result.Failure<PayslipDetailDto>(PayrollErrors.PeriodNotFound(payslip.PayrollPeriodId));
        }

        if (period.Status == PayrollPeriodStatus.Confirmed)
        {
            return Result.Failure<PayslipDetailDto>(PayrollErrors.PeriodAlreadyConfirmed);
        }

        payslip.AdjustKpiBonus(kpiBonusAmount, note);

        // Đồng bộ về bảng PayrollBonuses để tránh lệch giữa 2 luồng quản lý thưởng
        var month = period.PeriodStart.Month;
        var year = period.PeriodStart.Year;
        var empBonuses = await Context.PayrollBonuses
            .Where(b => b.EmployeeId == payslip.EmployeeId && b.Month == month && b.Year == year)
            .ToListAsync(cancellationToken);

        var holidayTotal = empBonuses
            .Where(b => !string.Equals(PayrollBonusTypes.Normalize(b.BonusType), PayrollBonusTypes.Kpi, StringComparison.OrdinalIgnoreCase))
            .Sum(b => b.Amount);
        var desiredKpiBonus = Math.Max(0m, kpiBonusAmount - holidayTotal);

        var kpiBonuses = empBonuses
            .Where(b => string.Equals(PayrollBonusTypes.Normalize(b.BonusType), PayrollBonusTypes.Kpi, StringComparison.OrdinalIgnoreCase))
            .OrderBy(b => b.CreatedDate)
            .ToList();

        if (desiredKpiBonus <= 0m)
        {
            if (kpiBonuses.Count > 0)
            {
                Context.PayrollBonuses.RemoveRange(kpiBonuses);
            }
        }
        else if (kpiBonuses.Count == 0)
        {
            await Context.PayrollBonuses.AddAsync(
                PayrollBonus.Create(payslip.EmployeeId, month, year, PayrollBonusTypes.Kpi, desiredKpiBonus, period.Id),
                cancellationToken);
        }
        else
        {
            kpiBonuses[0].Update(desiredKpiBonus, PayrollBonusTypes.Kpi);
            kpiBonuses[0].AssignPayrollPeriod(period.Id);
            if (kpiBonuses.Count > 1)
            {
                Context.PayrollBonuses.RemoveRange(kpiBonuses.Skip(1));
            }
        }

        await Context.SaveChangesAsync(cancellationToken);

        var detail = await GetPayslipDetailByIdAsync(payslipId, cancellationToken);
        if (detail == null)
        {
            return Result.Failure<PayslipDetailDto>(PayrollErrors.PayslipNotFound(payslipId));
        }

        return Result.Success(detail);
    }

    public async Task SyncEmployeeViolationPenaltyAsync(
        Guid employeeId,
        DateTime occurredAtUtc,
        CancellationToken cancellationToken = default)
    {
        var vnDate = DateOnly.FromDateTime(occurredAtUtc.Kind == DateTimeKind.Utc ? occurredAtUtc.AddHours(7) : occurredAtUtc);
        var openPeriod = await Context.PayrollPeriods
            .FirstOrDefaultAsync(p =>
                p.PeriodStart <= vnDate &&
                p.PeriodEnd >= vnDate &&
                p.Status != PayrollPeriodStatus.Confirmed,
                cancellationToken);

        if (openPeriod == null) return;

        var payslip = await Context.Payslips
            .FirstOrDefaultAsync(ps => ps.PayrollPeriodId == openPeriod.Id && ps.EmployeeId == employeeId, cancellationToken);

        if (payslip == null) return;

        var (_, _, periodStartUtc, periodEndUtc) =
            StaffPerformanceCalculator.GetVietnamMonthRange(openPeriod.PeriodStart.Month, openPeriod.PeriodStart.Year);

        var totalFine = await Context.Violations
            .AsNoTracking()
            .Where(v => v.EmployeeId == employeeId &&
                        v.Status == ViolationStatus.Confirmed &&
                        v.OccurredAt >= periodStartUtc &&
                        v.OccurredAt <= periodEndUtc)
            .SumAsync(v => (decimal?)v.FineAmount, cancellationToken) ?? 0m;

        payslip.UpdatePenalty(totalFine);
        await Context.SaveChangesAsync(cancellationToken);
    }

    public async Task FinalizePeriodRelatedRecordsAsync(
        PayrollPeriod period,
        CancellationToken cancellationToken = default)
    {
        var month = period.PeriodStart.Month;
        var year = period.PeriodStart.Year;

        var periodBonuses = await Context.PayrollBonuses
            .Where(b => b.Month == month && b.Year == year && b.PayrollPeriodId != period.Id)
            .ToListAsync(cancellationToken);

        foreach (var bonus in periodBonuses)
        {
            bonus.AssignPayrollPeriod(period.Id);
        }

        var periodKpis = await Context.EmployeeKpis
            .Where(k => k.Month == month && k.Year == year)
            .ToListAsync(cancellationToken);

        if (periodKpis.Count == 0) return;

        var (_, _, periodStartUtc, periodEndUtc) = StaffPerformanceCalculator.GetVietnamMonthRange(month, year);
        var empIds = periodKpis.Select(k => k.EmployeeId).Distinct().ToList();
        var employees = await Context.Employees.AsNoTracking()
            .Where(e => empIds.Contains(e.Id))
            .Select(e => new { e.Id, e.UserId })
            .ToListAsync(cancellationToken);

        var empToUser = employees.ToDictionary(e => e.Id, e => e.UserId);
        var userIds = employees.Select(e => e.UserId).Distinct().ToList();

        var trainersMap = await Context.Trainers.AsNoTracking()
            .Where(t => empIds.Contains(t.EmployeeId))
            .ToDictionaryAsync(t => t.EmployeeId, t => t.Id, cancellationToken);

        var trainerIdToUserId = trainersMap
            .Where(kv => empToUser.ContainsKey(kv.Key))
            .ToDictionary(kv => kv.Value, kv => empToUser[kv.Key]);

        var sessionsMap = await StaffPerformanceCalculator.GetCompletedPtSessionsByTrainerAsync(
            Context, trainersMap.Values.ToList(), periodStartUtc, periodEndUtc, cancellationToken);

        var revenueMap = await StaffPerformanceCalculator.GetNetSalesRevenueByUserAsync(
            Context, userIds, trainerIdToUserId, month, year, includeTrainerPackageAttribution: true, cancellationToken);

        var newMembersMap = await StaffPerformanceCalculator.GetNewMembersByUserAsync(
            Context, userIds, periodStartUtc, periodEndUtc, cancellationToken);

        foreach (var kpi in periodKpis)
        {
            if (!empToUser.TryGetValue(kpi.EmployeeId, out var userId)) continue;
            trainersMap.TryGetValue(kpi.EmployeeId, out var trainerId);
            sessionsMap.TryGetValue(trainerId, out var actualSessions);
            revenueMap.TryGetValue(userId, out var actualRevenue);
            newMembersMap.TryGetValue(userId, out var actualNewMembers);

            var (_, _, _, overallProgress) = StaffPerformanceCalculator.CalculateKpiProgress(
                kpi.TargetPtSessions, actualSessions,
                kpi.TargetRevenue, actualRevenue,
                kpi.TargetNewMembers, actualNewMembers);

            kpi.UpdateStatus(overallProgress >= 100m ? KpiStatus.Achieved : KpiStatus.Failed);
        }
    }

    public async Task ReopenPeriodRelatedRecordsAsync(
        PayrollPeriod period,
        Guid unlockedByUserId,
        CancellationToken cancellationToken = default)
    {
        var month = period.PeriodStart.Month;
        var year = period.PeriodStart.Year;

        // Mở lại các KPI đã bị chốt Failed trong kỳ về InProgress để tiếp tục cập nhật tiến độ
        var failedKpis = await Context.EmployeeKpis
            .Where(k => k.Month == month && k.Year == year && k.Status == KpiStatus.Failed)
            .ToListAsync(cancellationToken);

        foreach (var kpi in failedKpis)
        {
            kpi.UpdateStatus(KpiStatus.InProgress);
        }

        // Tự động hủy phiếu chi lương được sinh ra khi khóa kỳ này để tránh trùng chi phí khi khóa lại
        var descriptionPrefix = $"Chi lương nhân sự kỳ {period.PeriodStart:MM/yyyy}";
        var activeSalaryExpenses = await Context.Expenses
            .Where(e => e.Category == ExpenseCategory.Salary &&
                        e.Status == ExpenseStatus.Confirmed &&
                        e.Description.StartsWith(descriptionPrefix))
            .ToListAsync(cancellationToken);

        foreach (var expense in activeSalaryExpenses)
        {
            expense.Cancel(unlockedByUserId, $"Hủy tự động do mở khóa kỳ lương {period.PeriodStart:MM/yyyy}");
        }
    }

    public async Task<Dictionary<Guid, Guid>> GetEmployeeUserIdsMapAsync(
        IEnumerable<Guid> employeeIds,
        CancellationToken cancellationToken = default)
    {
        var ids = employeeIds.Where(id => id != Guid.Empty).Distinct().ToList();
        if (ids.Count == 0)
        {
            return [];
        }

        return await Context.Employees
            .AsNoTracking()
            .Where(e => ids.Contains(e.Id))
            .ToDictionaryAsync(e => e.Id, e => e.UserId, cancellationToken);
    }

    public async Task<MonthlyAttendanceSummaryDto> GetMonthlyAttendanceSummaryAsync(
        int month,
        int year,
        CancellationToken cancellationToken = default)
    {
        var (periodStart, periodEnd, periodStartUtc, periodEndUtc) =
            StaffPerformanceCalculator.GetVietnamMonthRange(month, year);

        var existingPeriod = await GetPeriodByDateRangeAsync(periodStart, periodEnd, cancellationToken);
        if (existingPeriod != null && existingPeriod.Status == PayrollPeriodStatus.Confirmed)
        {
            var detail = await GetPayrollPeriodDetailByIdAsync(existingPeriod.Id, cancellationToken);
            var lockedItems = detail?.Payslips ?? [];
            return new MonthlyAttendanceSummaryDto
            {
                PeriodId = existingPeriod.Id,
                PeriodStatus = existingPeriod.Status,
                Month = month,
                Year = year,
                IsLive = false,
                TotalEmployees = lockedItems.Count,
                TotalSalary = lockedItems.Sum(x => x.TotalSalary),
                Items = lockedItems
            };
        }

        // Chế độ tổng hợp trực tiếp (live) theo dữ liệu chấm công, dạy PT, bán gói, thưởng & vi phạm thực tế trong tháng
        var attendanceRecords = await (from att in Context.EmployeeAttendanceRecords.AsNoTracking()
                                       join sch in Context.EmployeeWorkSchedules.AsNoTracking() on att.WorkScheduleId equals sch.Id
                                       where sch.WorkDate >= periodStart &&
                                             sch.WorkDate <= periodEnd &&
                                             (sch.Status == ScheduleStatus.Approved || sch.Status == ScheduleStatus.Completed) &&
                                             att.Status != AttendanceStatus.Absent &&
                                             att.CheckInAt != null
                                       select new
                                       {
                                           sch.EmployeeId,
                                           att.LateMinutes,
                                           att.EarlyLeaveMinutes
                                       }).ToListAsync(cancellationToken);

        var attendanceStatsMap = attendanceRecords
            .GroupBy(a => a.EmployeeId)
            .ToDictionary(
                g => g.Key,
                g => new
                {
                    AttendedShifts = g.Count(),
                    LateCount = g.Count(x => x.LateMinutes > 0),
                    EarlyLeaveCount = g.Count(x => x.EarlyLeaveMinutes > 0)
                });

        var violationsMap = await Context.Violations
            .AsNoTracking()
            .Where(v => v.Status == ViolationStatus.Confirmed &&
                        v.OccurredAt >= periodStartUtc &&
                        v.OccurredAt <= periodEndUtc)
            .GroupBy(v => v.EmployeeId)
            .Select(g => new { EmployeeId = g.Key, TotalFine = g.Sum(v => v.FineAmount) })
            .ToDictionaryAsync(x => x.EmployeeId, x => x.TotalFine, cancellationToken);

        var bonusesMap = await Context.PayrollBonuses
            .AsNoTracking()
            .Where(b => b.Month == month && b.Year == year)
            .GroupBy(b => b.EmployeeId)
            .Select(g => new { EmployeeId = g.Key, TotalBonus = g.Sum(b => b.Amount) })
            .ToDictionaryAsync(x => x.EmployeeId, x => x.TotalBonus, cancellationToken);

        var employees = await (from emp in Context.Employees.AsNoTracking()
                               where !emp.IsDeleted
                               join usr in Context.Users.AsNoTracking() on emp.UserId equals usr.Id
                               select new
                               {
                                   Employee = emp,
                                   UserName = usr.FullName,
                                   AvatarUrl = usr.AvatarUrl
                               }).ToListAsync(cancellationToken);

        if (employees.Count == 0)
        {
            return new MonthlyAttendanceSummaryDto
            {
                PeriodId = existingPeriod?.Id,
                PeriodStatus = existingPeriod?.Status,
                Month = month,
                Year = year,
                IsLive = true,
                TotalEmployees = 0,
                TotalSalary = 0m,
                Items = []
            };
        }

        var employeeIds = employees.Select(x => x.Employee.Id).ToList();
        var employeeToUserMap = employees.ToDictionary(x => x.Employee.Id, x => x.Employee.UserId);
        var trainersMap = await Context.Trainers
            .AsNoTracking()
            .Where(t => employeeIds.Contains(t.EmployeeId))
            .ToDictionaryAsync(t => t.EmployeeId, t => t.Id, cancellationToken);

        var trainerIds = trainersMap.Values.ToList();
        var trainerIdToUserId = trainersMap
            .Where(kv => employeeToUserMap.ContainsKey(kv.Key))
            .ToDictionary(kv => kv.Value, kv => employeeToUserMap[kv.Key]);

        var completedSessionStatsMap = await StaffPerformanceCalculator.GetCompletedPtSessionStatsByTrainerAsync(
            Context, trainerIds, periodStartUtc, periodEndUtc, cancellationToken);

        var employeeUserIds = employees.Select(x => x.Employee.UserId).Distinct().ToList();
        var salesRevenueMap = await StaffPerformanceCalculator.GetNetSalesRevenueByUserAsync(
            Context, employeeUserIds, trainerIdToUserId, month, year, includeTrainerPackageAttribution: false, cancellationToken);

        var roleFormulas = await Context.SalaryFormulas
            .AsNoTracking()
            .Where(f => f.Status == EmployeeStatus.Active && f.TargetRole != "ALL" && f.EffectiveDate <= periodEnd)
            .OrderByDescending(f => f.EffectiveDate)
            .ThenByDescending(f => f.CreatedDate)
            .ToListAsync(cancellationToken);

        var existingPayslipsMap = existingPeriod != null
            ? await Context.Payslips
                .AsNoTracking()
                .Where(ps => ps.PayrollPeriodId == existingPeriod.Id)
                .ToDictionaryAsync(ps => ps.EmployeeId, cancellationToken)
            : [];

        var nowUtc = DateTime.UtcNow;
        var liveItems = new List<PayslipSummaryDto>();

        foreach (var entry in employees.OrderBy(x => x.UserName))
        {
            var emp = entry.Employee;
            attendanceStatsMap.TryGetValue(emp.Id, out var attStats);
            var workedShifts = attStats?.AttendedShifts ?? 0;
            var lateCount = attStats?.LateCount ?? 0;
            var earlyLeaveCount = attStats?.EarlyLeaveCount ?? 0;

            var ptSessionsCount = 0;
            var ptSessionRevenue = 0m;
            if (trainersMap.TryGetValue(emp.Id, out var trainerId) &&
                completedSessionStatsMap.TryGetValue(trainerId, out var ptStats))
            {
                ptSessionsCount = ptStats.Count;
                ptSessionRevenue = ptStats.TotalSessionRevenue;
            }

            salesRevenueMap.TryGetValue(emp.UserId, out var salesRevenue);
            violationsMap.TryGetValue(emp.Id, out var penaltyAmount);
            bonusesMap.TryGetValue(emp.Id, out var kpiBonusAmount);

            // Chỉ hiển thị nhân viên đã có phát sinh dữ liệu trong tháng (chấm công / dạy PT / doanh số / thưởng / vi phạm)
            var hasMonthlyActivity =
                workedShifts > 0 ||
                ptSessionsCount > 0 ||
                salesRevenue > 0m ||
                penaltyAmount > 0m ||
                kpiBonusAmount > 0m;

            if (!hasMonthlyActivity)
            {
                continue;
            }

            var formula = roleFormulas.FirstOrDefault(f =>
                string.Equals(f.TargetRole, emp.Position, StringComparison.OrdinalIgnoreCase))
                ?? roleFormulas.FirstOrDefault();

            var standardWorkDays = formula?.StandardWorkDays > 0 ? formula.StandardWorkDays : 26;
            var (calculatedBaseSalary, _, teachingAmount, commissionAmount) = ComputeSalaryBreakdown(
                emp.BaseSalaryRate,
                workedShifts,
                ptSessionRevenue,
                salesRevenue,
                formula);

            var totalBonus = teachingAmount + commissionAmount + kpiBonusAmount;
            var totalSalary = Math.Max(0m, calculatedBaseSalary + totalBonus - penaltyAmount);

            existingPayslipsMap.TryGetValue(emp.Id, out var existingPayslip);

            liveItems.Add(new PayslipSummaryDto
            {
                Id = existingPayslip?.Id ?? emp.Id,
                PayrollPeriodId = existingPeriod?.Id ?? Guid.Empty,
                PeriodMonth = month,
                PeriodYear = year,
                EmployeeId = emp.Id,
                EmployeeCode = emp.EmployeeCode,
                EmployeeName = entry.UserName,
                EmployeeAvatarUrl = entry.AvatarUrl,
                Position = emp.Position,
                BaseSalary = calculatedBaseSalary,
                WorkedShifts = workedShifts,
                StandardWorkDays = standardWorkDays,
                LateCount = lateCount,
                EarlyLeaveCount = earlyLeaveCount,
                BonusAmount = totalBonus,
                PenaltyAmount = penaltyAmount,
                TotalSalary = totalSalary,
                Status = existingPayslip?.Status ?? PayslipStatus.Live,
                GeneratedAt = existingPayslip?.GeneratedAt ?? nowUtc,
                PtSessionsCount = ptSessionsCount,
                PtTeachingAmount = teachingAmount,
                SalesRevenue = salesRevenue,
                CommissionAmount = commissionAmount,
                KpiBonusAmount = kpiBonusAmount
            });
        }

        return new MonthlyAttendanceSummaryDto
        {
            PeriodId = existingPeriod?.Id,
            PeriodStatus = existingPeriod?.Status,
            Month = month,
            Year = year,
            IsLive = true,
            TotalEmployees = liveItems.Count,
            TotalSalary = liveItems.Sum(x => x.TotalSalary),
            Items = liveItems
        };
    }

    private static (decimal BaseSalary, decimal PtSharePercent, decimal TeachingAmount, decimal CommissionAmount) ComputeSalaryBreakdown(
        decimal employeeBaseSalaryRate,
        int workedShifts,
        decimal ptSessionRevenue,
        decimal salesRevenue,
        SalaryFormula? formula)
    {
        var baseSalaryRate = (employeeBaseSalaryRate > 0m && employeeBaseSalaryRate <= 1_000_000m)
            ? employeeBaseSalaryRate
            : (formula?.BaseRate ?? 0m);

        var calculatedBaseSalary = Math.Round(baseSalaryRate * workedShifts, 2);

        // Thù lao dạy PT tính theo % chia sẻ (0-70%) trên giá thực tế từng buổi tập của HLV đó (PriceAtBooking)
        var ptSharePercent = formula != null ? Math.Clamp(formula.PricePerPtSession, 0m, 70m) : 0m;
        var teachingAmount = ptSharePercent > 0m && ptSessionRevenue > 0m
            ? Math.Round(ptSessionRevenue * (ptSharePercent / 100m), 2)
            : 0m;

        var commissionPercent = formula?.SalesCommissionPercent ?? 0m;
        var commissionAmount = commissionPercent > 0m
            ? Math.Round(salesRevenue * (commissionPercent / 100m), 2)
            : 0m;

        return (calculatedBaseSalary, ptSharePercent, teachingAmount, commissionAmount);
    }
}
