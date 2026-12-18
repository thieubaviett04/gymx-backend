using GymX.Application.Common.Interfaces.Repositories;
using GymX.Application.Modules.PayrollBonuses.DTOs;
using GymX.Domain.Common.Models;
using GymX.Domain.Constants;
using GymX.Domain.Constants.Payroll;
using GymX.Domain.Entities.Payroll;
using GymX.Domain.Errors;
using GymX.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace GymX.Infrastructure.Repositories;

public class PayrollBonusRepository(ApplicationDbContext context)
    : GenericRepository<PayrollBonus>(context), IPayrollBonusRepository
{
    public async Task<PayrollBonusPagedResultDto> GetBonusesPagedAsync(
        int? month,
        int? year,
        string? search,
        string? position,
        string? bonusType,
        int pageIndex,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        var query = from b in Context.PayrollBonuses.AsNoTracking()
                    join emp in Context.Employees.AsNoTracking() on b.EmployeeId equals emp.Id
                    join user in Context.Users.AsNoTracking() on emp.UserId equals user.Id
                    select new
                    {
                        Bonus = b,
                        Employee = emp,
                        User = user
                    };

        if (month.HasValue && month.Value >= 1 && month.Value <= 12)
        {
            query = query.Where(x => x.Bonus.Month == month.Value);
        }

        if (year.HasValue && year.Value > 2000)
        {
            query = query.Where(x => x.Bonus.Year == year.Value);
        }

        if (!string.IsNullOrWhiteSpace(position))
        {
            var normalizedPosition = position.Trim().ToUpperInvariant();
            query = query.Where(x => x.Employee.Position == normalizedPosition);
        }

        if (!string.IsNullOrWhiteSpace(bonusType))
        {
            var normalizedBonusType = bonusType.Trim().ToUpperInvariant();
            query = query.Where(x => x.Bonus.BonusType == normalizedBonusType);
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var pattern = $"%{search.Trim()}%";
            query = query.Where(x =>
                EF.Functions.ILike(x.Employee.EmployeeCode, pattern) ||
                EF.Functions.ILike(x.User.FullName, pattern) ||
                EF.Functions.ILike(x.Bonus.Reason, pattern));
        }

        var totalCount = await query.CountAsync(cancellationToken);
        var totalBonusAmount = await query.SumAsync(x => x.Bonus.Amount, cancellationToken);

        var pagedItems = await query
            .OrderByDescending(x => x.Bonus.CreatedDate)
            .Skip((pageIndex - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        var monthYears = pagedItems
            .Select(x => (x.Bonus.Month, x.Bonus.Year))
            .Distinct()
            .ToList();

        var periodStatusById = new Dictionary<Guid, string>();
        var periodStatusByMonthYear = new Dictionary<(int Month, int Year), string>();
        if (monthYears.Count > 0)
        {
            var periodStartDates = monthYears
                .Select(my => new DateOnly(my.Year, my.Month, 1))
                .Distinct()
                .ToList();

            var periods = await Context.PayrollPeriods.AsNoTracking()
                .Where(p => periodStartDates.Contains(p.PeriodStart))
                .Select(p => new { p.Id, p.PeriodStart, p.Status })
                .ToListAsync(cancellationToken);

            foreach (var period in periods)
            {
                periodStatusById[period.Id] = period.Status;
                periodStatusByMonthYear[(period.PeriodStart.Month, period.PeriodStart.Year)] = period.Status;
            }
        }

        var nowVn = DateTime.UtcNow.AddHours(7);
        var targetMonth = month ?? nowVn.Month;
        var targetYear = year ?? nowVn.Year;
        var mStart = new DateOnly(targetYear, targetMonth, 1);
        var mEnd = mStart.AddMonths(1).AddDays(-1);
        var mStartUtc = mStart.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc).AddHours(-7);
        var mEndUtc = mEnd.ToDateTime(TimeOnly.MaxValue, DateTimeKind.Utc).AddHours(-7);

        var empIds = pagedItems.Select(x => x.Employee.Id).Distinct().ToList();
        var trainers = await Context.Trainers.AsNoTracking()
            .Where(t => empIds.Contains(t.EmployeeId))
            .ToDictionaryAsync(t => t.EmployeeId, t => t.Id, cancellationToken);

        var trainerIds = trainers.Values.ToList();
        var ptMap = await Context.TrainingSessions.AsNoTracking()
            .Where(s => trainerIds.Contains(s.TrainerId) &&
                        s.StartAt >= mStartUtc &&
                        s.StartAt <= mEndUtc &&
                        s.Status == TrainingSessionStatus.Completed)
            .GroupBy(s => s.TrainerId)
            .Select(g => new { TrainerId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.TrainerId, x => x.Count, cancellationToken);

        var attMap = await (from a in Context.EmployeeAttendanceRecords.AsNoTracking()
                            join s in Context.EmployeeWorkSchedules.AsNoTracking() on a.WorkScheduleId equals s.Id
                            where empIds.Contains(s.EmployeeId) &&
                                  s.WorkDate >= mStart &&
                                  s.WorkDate <= mEnd &&
                                  (s.Status == ScheduleStatus.Approved || s.Status == ScheduleStatus.Completed) &&
                                  a.CheckInAt != null &&
                                  a.Status != AttendanceStatus.Absent
                            group a by s.EmployeeId into g
                            select new { EmployeeId = g.Key, Attended = g.Count() })
                            .ToDictionaryAsync(x => x.EmployeeId, x => x.Attended, cancellationToken);

        var dtos = pagedItems.Select(x =>
        {
            var periodStatus = PayrollPeriodStatus.Draft;
            if (x.Bonus.PayrollPeriodId.HasValue && periodStatusById.TryGetValue(x.Bonus.PayrollPeriodId.Value, out var stById))
            {
                periodStatus = stById;
            }
            else if (periodStatusByMonthYear.TryGetValue((x.Bonus.Month, x.Bonus.Year), out var stByMonthYear))
            {
                periodStatus = stByMonthYear;
            }

            string perf;
            if (string.Equals(x.Employee.Position, "TRAINER", StringComparison.OrdinalIgnoreCase))
            {
                var ptCount = trainers.TryGetValue(x.Employee.Id, out var trId) && ptMap.TryGetValue(trId, out var c) ? c : 0;
                var shifts = attMap.TryGetValue(x.Employee.Id, out var d) ? d : 0;
                perf = $"{shifts} ca công, {ptCount} buổi PT";
            }
            else
            {
                var shifts = attMap.TryGetValue(x.Employee.Id, out var d) ? d : 0;
                perf = $"{shifts} ca công chấm công";
            }

            return new PayrollBonusDto
            {
                Id = x.Bonus.Id,
                EmployeeId = x.Employee.Id,
                EmployeeCode = x.Employee.EmployeeCode,
                EmployeeName = x.User.FullName,
                AvatarUrl = x.User.AvatarUrl,
                Position = x.Employee.Position,
                Month = x.Bonus.Month,
                Year = x.Bonus.Year,
                BonusType = PayrollBonusTypes.Normalize(x.Bonus.BonusType),
                Amount = x.Bonus.Amount,
                Reason = PayrollBonusTypes.GetDefaultReason(x.Bonus.BonusType),
                MonthlyPerformance = perf,
                PayrollPeriodStatus = periodStatus,
                CreatedAt = x.Bonus.CreatedDate
            };
        }).ToList();

        return new PayrollBonusPagedResultDto
        {
            Items = dtos,
            TotalBonusAmount = totalBonusAmount,
            TotalCount = totalCount,
            PageIndex = pageIndex,
            PageSize = pageSize
        };
    }

    public async Task<Result<int>> CreateBonusesAsync(
        int month,
        int year,
        string bonusType,
        string targetType,
        string? position,
        List<Guid>? employeeIds,
        decimal amount,
        CancellationToken cancellationToken = default)
    {
        if (!PayrollBonusTypes.IsValid(bonusType))
        {
            return Result.Failure<int>(Error.Validation("PayrollBonus.InvalidBonusType", "Hình thức thưởng chỉ hỗ trợ Thưởng KPI hoặc Thưởng lễ tết."));
        }

        if (amount <= 0)
        {
            return Result.Failure<int>(Error.Validation("PayrollBonus.InvalidAmount", "Số tiền khen thưởng phải lớn hơn 0."));
        }

        var periodStart = new DateOnly(year, month, 1);
        var periodEnd = periodStart.AddMonths(1).AddDays(-1);
        var existingPeriod = await Context.PayrollPeriods
            .FirstOrDefaultAsync(p => p.PeriodStart == periodStart && p.PeriodEnd == periodEnd, cancellationToken);

        if (existingPeriod != null && existingPeriod.Status == PayrollPeriodStatus.Confirmed)
        {
            return Result.Failure<int>(Error.Conflict("Payroll.PeriodAlreadyConfirmed", "Kỳ tính lương này đã được chốt và khóa sổ. Không thể thêm khoản khen thưởng mới."));
        }

        var empQuery = Context.Employees.Where(e => !e.IsDeleted && e.EmploymentStatus == EmployeeStatus.Active);
        var normalizedTarget = string.IsNullOrWhiteSpace(targetType) ? PayrollBonusTargetTypes.Individual : targetType.Trim().ToUpperInvariant();

        if (normalizedTarget == PayrollBonusTargetTypes.ByPosition)
        {
            if (string.IsNullOrWhiteSpace(position))
            {
                return Result.Failure<int>(Error.Validation("PayrollBonus.PositionRequired", "Vui lòng chọn chức danh khi thưởng theo chức danh."));
            }

            var pUpper = position.Trim().ToUpperInvariant();
            empQuery = empQuery.Where(e => e.Position == pUpper);
        }
        else if (normalizedTarget == PayrollBonusTargetTypes.Individual)
        {
            if (employeeIds == null || employeeIds.Count == 0)
            {
                return Result.Failure<int>(Error.Validation("PayrollBonus.EmployeesRequired", "Vui lòng chọn ít nhất một nhân viên để khen thưởng."));
            }

            empQuery = empQuery.Where(e => employeeIds.Contains(e.Id));
        }

        var targetEmployees = await empQuery.ToListAsync(cancellationToken);
        if (targetEmployees.Count == 0)
        {
            return Result.Failure<int>(Error.Validation("PayrollBonus.NoEmployees", "Không tìm thấy nhân viên phù hợp với tiêu chí thưởng."));
        }

        var bonusEntities = new List<PayrollBonus>();
        foreach (var emp in targetEmployees)
        {
            var bonus = PayrollBonus.Create(
                emp.Id,
                month,
                year,
                bonusType,
                amount,
                existingPeriod?.Id);
            bonusEntities.Add(bonus);
        }

        await Context.PayrollBonuses.AddRangeAsync(bonusEntities, cancellationToken);
        await Context.SaveChangesAsync(cancellationToken);

        if (existingPeriod != null)
        {
            await SyncPayslipsKpiBonusAsync(existingPeriod.Id, month, year, targetEmployees.Select(e => e.Id), cancellationToken);
        }

        return Result.Success(bonusEntities.Count);
    }

    public async Task<Result<PayrollBonusDto>> UpdateBonusAsync(
        Guid id,
        decimal amount,
        string bonusType,
        CancellationToken cancellationToken = default)
    {
        if (!PayrollBonusTypes.IsValid(bonusType))
        {
            return Result.Failure<PayrollBonusDto>(Error.Validation("PayrollBonus.InvalidBonusType", "Hình thức thưởng chỉ hỗ trợ Thưởng KPI hoặc Thưởng lễ tết."));
        }

        if (amount < 0)
        {
            return Result.Failure<PayrollBonusDto>(Error.Validation("PayrollBonus.InvalidAmount", "Số tiền khen thưởng không được âm."));
        }

        var bonus = await Context.PayrollBonuses.FirstOrDefaultAsync(b => b.Id == id, cancellationToken);
        if (bonus == null)
        {
            return Result.Failure<PayrollBonusDto>(Error.NotFound("PayrollBonus.NotFound", "Không tìm thấy bản ghi khen thưởng."));
        }

        var periodStart = new DateOnly(bonus.Year, bonus.Month, 1);
        var periodEnd = periodStart.AddMonths(1).AddDays(-1);
        var period = await Context.PayrollPeriods
            .FirstOrDefaultAsync(p => p.PeriodStart == periodStart && p.PeriodEnd == periodEnd, cancellationToken);

        if (period != null && period.Status == PayrollPeriodStatus.Confirmed)
        {
            return Result.Failure<PayrollBonusDto>(Error.Conflict("Payroll.PeriodAlreadyConfirmed", "Kỳ tính lương này đã được chốt và khóa sổ. Không thể chỉnh sửa khen thưởng."));
        }

        bonus.Update(amount, bonusType);
        await Context.SaveChangesAsync(cancellationToken);

        if (period != null)
        {
            await SyncPayslipsKpiBonusAsync(period.Id, bonus.Month, bonus.Year, [bonus.EmployeeId], cancellationToken);
        }

        var emp = await Context.Employees.AsNoTracking().FirstOrDefaultAsync(e => e.Id == bonus.EmployeeId, cancellationToken);
        var user = emp != null ? await Context.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == emp.UserId, cancellationToken) : null;

        var dto = new PayrollBonusDto
        {
            Id = bonus.Id,
            EmployeeId = bonus.EmployeeId,
            EmployeeCode = emp?.EmployeeCode ?? string.Empty,
            EmployeeName = user?.FullName ?? string.Empty,
            AvatarUrl = user?.AvatarUrl,
            Position = emp?.Position ?? string.Empty,
            Month = bonus.Month,
            Year = bonus.Year,
            BonusType = bonus.BonusType,
            Amount = bonus.Amount,
            Reason = bonus.Reason,
            PayrollPeriodStatus = period?.Status ?? PayrollPeriodStatus.Draft,
            CreatedAt = bonus.CreatedDate
        };

        return Result.Success(dto);
    }

    public async Task<Result<bool>> DeleteBonusAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var bonus = await Context.PayrollBonuses.FirstOrDefaultAsync(b => b.Id == id, cancellationToken);
        if (bonus == null)
        {
            return Result.Failure<bool>(Error.NotFound("PayrollBonus.NotFound", "Không tìm thấy bản ghi khen thưởng."));
        }

        var periodStart = new DateOnly(bonus.Year, bonus.Month, 1);
        var periodEnd = periodStart.AddMonths(1).AddDays(-1);
        var period = await Context.PayrollPeriods
            .FirstOrDefaultAsync(p => p.PeriodStart == periodStart && p.PeriodEnd == periodEnd, cancellationToken);

        if (period != null && period.Status == PayrollPeriodStatus.Confirmed)
        {
            return Result.Failure<bool>(Error.Conflict("Payroll.PeriodAlreadyConfirmed", "Kỳ tính lương này đã được chốt và khóa sổ. Không thể xóa khen thưởng."));
        }

        Context.PayrollBonuses.Remove(bonus);
        await Context.SaveChangesAsync(cancellationToken);

        if (period != null)
        {
            await SyncPayslipsKpiBonusAsync(period.Id, bonus.Month, bonus.Year, [bonus.EmployeeId], cancellationToken);
        }

        return Result.Success(true);
    }

    public async Task<IReadOnlyCollection<BonusEmployeeLookupDto>> GetEmployeesLookupAsync(
        int? month,
        int? year,
        string? search,
        CancellationToken cancellationToken = default)
    {
        var query = from emp in Context.Employees.AsNoTracking()
                    where !emp.IsDeleted && emp.EmploymentStatus == EmployeeStatus.Active
                    join user in Context.Users.AsNoTracking() on emp.UserId equals user.Id
                    select new
                    {
                        emp.Id,
                        emp.EmployeeCode,
                        emp.Position,
                        user.FullName,
                        user.AvatarUrl
                    };

        if (!string.IsNullOrWhiteSpace(search))
        {
            var pattern = $"%{search.Trim()}%";
            query = query.Where(x => EF.Functions.ILike(x.EmployeeCode, pattern) || EF.Functions.ILike(x.FullName, pattern));
        }

        var list = await query.OrderBy(x => x.EmployeeCode).ToListAsync(cancellationToken);

        var nowVn = DateTime.UtcNow.AddHours(7);
        var targetMonth = month ?? nowVn.Month;
        var targetYear = year ?? nowVn.Year;
        var mStart = new DateOnly(targetYear, targetMonth, 1);
        var mEnd = mStart.AddMonths(1).AddDays(-1);
        var mStartUtc = mStart.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc).AddHours(-7);
        var mEndUtc = mEnd.ToDateTime(TimeOnly.MaxValue, DateTimeKind.Utc).AddHours(-7);

        var empIds = list.Select(x => x.Id).ToList();
        var trainers = await Context.Trainers.AsNoTracking()
            .Where(t => empIds.Contains(t.EmployeeId))
            .ToDictionaryAsync(t => t.EmployeeId, t => t.Id, cancellationToken);

        var trainerIds = trainers.Values.ToList();
        var ptMap = await Context.TrainingSessions.AsNoTracking()
            .Where(s => trainerIds.Contains(s.TrainerId) &&
                        s.StartAt >= mStartUtc &&
                        s.StartAt <= mEndUtc &&
                        s.Status == TrainingSessionStatus.Completed)
            .GroupBy(s => s.TrainerId)
            .Select(g => new { TrainerId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.TrainerId, x => x.Count, cancellationToken);

        var attMap = await (from a in Context.EmployeeAttendanceRecords.AsNoTracking()
                            join s in Context.EmployeeWorkSchedules.AsNoTracking() on a.WorkScheduleId equals s.Id
                            where empIds.Contains(s.EmployeeId) &&
                                  s.WorkDate >= mStart &&
                                  s.WorkDate <= mEnd &&
                                  (s.Status == ScheduleStatus.Approved || s.Status == ScheduleStatus.Completed) &&
                                  a.CheckInAt != null &&
                                  a.Status != AttendanceStatus.Absent
                            group a by s.EmployeeId into g
                            select new { EmployeeId = g.Key, Attended = g.Count() })
                            .ToDictionaryAsync(x => x.EmployeeId, x => x.Attended, cancellationToken);

        return list.Select(x =>
        {
            string perf;
            if (string.Equals(x.Position, "TRAINER", StringComparison.OrdinalIgnoreCase))
            {
                var ptCount = trainers.TryGetValue(x.Id, out var trId) && ptMap.TryGetValue(trId, out var c) ? c : 0;
                var shifts = attMap.TryGetValue(x.Id, out var d) ? d : 0;
                perf = $"{shifts} ca, {ptCount} buổi PT";
            }
            else
            {
                var shifts = attMap.TryGetValue(x.Id, out var d) ? d : 0;
                perf = $"{shifts} ca công";
            }

            return new BonusEmployeeLookupDto
            {
                EmployeeId = x.Id,
                EmployeeCode = x.EmployeeCode,
                FullName = x.FullName,
                AvatarUrl = x.AvatarUrl,
                Position = x.Position,
                MonthlyPerformance = perf
            };
        }).ToList();
    }

    private async Task SyncPayslipsKpiBonusAsync(
        Guid periodId,
        int month,
        int year,
        IEnumerable<Guid>? affectedEmployeeIds,
        CancellationToken cancellationToken)
    {
        var employeeIdSet = affectedEmployeeIds?.Distinct().ToList();
        var payslipsQuery = Context.Payslips
            .Where(ps => ps.PayrollPeriodId == periodId && ps.Status != PayslipStatus.Finalized);

        if (employeeIdSet is { Count: > 0 })
        {
            payslipsQuery = payslipsQuery.Where(ps => employeeIdSet.Contains(ps.EmployeeId));
        }

        var payslips = await payslipsQuery.ToListAsync(cancellationToken);
        if (payslips.Count == 0) return;

        var targetIds = payslips.Select(ps => ps.EmployeeId).Distinct().ToList();
        var bonuses = await Context.PayrollBonuses.AsNoTracking()
            .Where(b => b.Month == month && b.Year == year && targetIds.Contains(b.EmployeeId))
            .ToListAsync(cancellationToken);

        var bonusSumMap = bonuses
            .GroupBy(b => b.EmployeeId)
            .ToDictionary(g => g.Key, g => g.Sum(b => b.Amount));

        foreach (var slip in payslips)
        {
            bonusSumMap.TryGetValue(slip.EmployeeId, out var totalBonus);
            slip.AdjustKpiBonus(totalBonus, null);
        }

        await Context.SaveChangesAsync(cancellationToken);
    }
}
