using GymX.Application.Common.Interfaces.Repositories;
using GymX.Application.Modules.Schedules.DTOs.Response;
using GymX.Domain.Common.Models;
using GymX.Domain.Constants;
using GymX.Domain.Entities.Attendance;
using GymX.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace GymX.Infrastructure.Repositories;

public class WorkScheduleRepository(ApplicationDbContext context) : GenericRepository<EmployeeWorkSchedule>(context), IWorkScheduleRepository
{
    public Task<bool> ExistsDuplicateAsync(Guid employeeId, Guid shiftId, DateOnly workDate, CancellationToken cancellationToken = default)
    {
        return DbSet.AnyAsync(s => s.EmployeeId == employeeId && s.ShiftId == shiftId && s.WorkDate == workDate && s.Status != ScheduleStatus.Cancelled, cancellationToken);
    }

    public Task<bool> HasActiveScheduleOnDateAsync(Guid employeeId, DateOnly workDate, CancellationToken cancellationToken = default)
    {
        return DbSet.AnyAsync(
            s => s.EmployeeId == employeeId &&
                 s.WorkDate == workDate &&
                 s.Status != ScheduleStatus.Cancelled &&
                 s.Status != ScheduleStatus.Rejected,
            cancellationToken);
    }

    public Task<EmployeeWorkSchedule?> GetExistingEntryAsync(Guid employeeId, Guid shiftId, DateOnly workDate, CancellationToken cancellationToken = default)
    {
        return DbSet.FirstOrDefaultAsync(s => s.EmployeeId == employeeId && s.ShiftId == shiftId && s.WorkDate == workDate, cancellationToken);
    }

    public Task<bool> HasAttendanceRecordAsync(Guid workScheduleId, CancellationToken cancellationToken = default)
    {
        return Context.EmployeeAttendanceRecords.AsNoTracking().AnyAsync(a => a.WorkScheduleId == workScheduleId, cancellationToken);
    }

    public Task<int> CountApprovedByShiftAndDateAsync(Guid shiftId, DateOnly workDate, CancellationToken cancellationToken = default)
    {
        return DbSet.CountAsync(s => s.ShiftId == shiftId && s.WorkDate == workDate && s.Status == ScheduleStatus.Approved, cancellationToken);
    }

    public Task<List<EmployeeWorkSchedule>> GetByIdsAsync(IEnumerable<Guid> ids, CancellationToken cancellationToken = default)
    {
        var idList = ids.ToList();
        return DbSet.Where(s => idList.Contains(s.Id)).ToListAsync(cancellationToken);
    }

    public async Task<WeeklyScheduleGridDto> GetWeeklyGridAsync(DateOnly weekStart, bool includeCancelled = false, Guid? employeeId = null, CancellationToken cancellationToken = default)
    {
        var weekEnd = weekStart.AddDays(6);

        var shifts = await Context.ShiftDefinitions
            .AsNoTracking()
            .Where(s => s.Status == "ACTIVE")
            .OrderBy(s => s.StartTime)
            .ToListAsync(cancellationToken);

        var schedules = await (from s in DbSet.AsNoTracking()
                               where s.WorkDate >= weekStart
                                  && s.WorkDate <= weekEnd
                                  && (includeCancelled || s.Status != ScheduleStatus.Cancelled)
                                  && (!employeeId.HasValue || s.EmployeeId == employeeId.Value)
                               join e in Context.Employees.AsNoTracking() on s.EmployeeId equals e.Id
                               join u in Context.Users.AsNoTracking() on e.UserId equals u.Id
                               join att in Context.EmployeeAttendanceRecords.AsNoTracking() on s.Id equals att.WorkScheduleId into attGroup
                               from att in attGroup.DefaultIfEmpty()
                               select new
                               {
                                   ScheduleId = s.Id,
                                   s.ShiftId,
                                   s.WorkDate,
                                   s.EmployeeId,
                                   EmployeeName = u.FullName,
                                   EmployeeCode = e.EmployeeCode,
                                   AvatarUrl = u.AvatarUrl,
                                   Position = e.Position,
                                   Status = s.Status,
                                   RegisteredAt = s.RegisteredAt,
                                   ApprovedAt = s.ApprovedAt,
                                   RejectedAt = s.RejectedAt,
                                   RejectionReason = s.RejectionReason,
                                   HasAttendance = att != null,
                                   CheckInAt = att != null ? att.CheckInAt : null,
                                   CheckOutAt = att != null ? att.CheckOutAt : null,
                                   LateMinutes = att != null ? att.LateMinutes : 0,
                                   EarlyLeaveMinutes = att != null ? att.EarlyLeaveMinutes : 0,
                                   Note = s.Note
                               }).ToListAsync(cancellationToken);

        var schedulesGroup = schedules
            .GroupBy(s => (s.WorkDate, s.ShiftId))
            .ToDictionary(g => g.Key, g => g.ToList());

        var days = new List<WeekDayDto>();

        for (var i = 0; i < 7; i++)
        {
            var date = weekStart.AddDays(i);
            var dayShifts = new List<DayShiftDto>();

            foreach (var shift in shifts)
            {
                var shiftRegistrations = new List<ScheduleRegistrationDto>();

                if (schedulesGroup.TryGetValue((date, shift.Id), out var matching))
                {
                    shiftRegistrations = matching.Select(m => new ScheduleRegistrationDto
                    {
                        ScheduleId = m.ScheduleId,
                        EmployeeId = m.EmployeeId,
                        EmployeeName = m.EmployeeName,
                        EmployeeCode = m.EmployeeCode,
                        AvatarUrl = m.AvatarUrl,
                        Position = m.Position,
                        Status = m.Status,
                        RegisteredAt = m.RegisteredAt.ToString("yyyy-MM-ddTHH:mm:ssZ"),
                        ApprovedAt = m.ApprovedAt?.ToString("yyyy-MM-ddTHH:mm:ssZ"),
                        RejectedAt = m.RejectedAt?.ToString("yyyy-MM-ddTHH:mm:ssZ"),
                        RejectionReason = m.RejectionReason,
                        HasAttendance = m.HasAttendance,
                        CheckInAt = m.CheckInAt?.ToString("yyyy-MM-ddTHH:mm:ssZ"),
                        CheckOutAt = m.CheckOutAt?.ToString("yyyy-MM-ddTHH:mm:ssZ"),
                        LateMinutes = m.LateMinutes,
                        EarlyLeaveMinutes = m.EarlyLeaveMinutes,
                        Note = m.Note
                    }).ToList();
                }

                dayShifts.Add(new DayShiftDto
                {
                    ShiftId = shift.Id,
                    ShiftName = shift.Name,
                    StartTime = shift.StartTime.ToString("HH:mm"),
                    EndTime = shift.EndTime.ToString("HH:mm"),
                    MaxEmployees = shift.MaxEmployees,
                    Registrations = shiftRegistrations
                });
            }

            days.Add(new WeekDayDto
            {
                Date = date.ToString("yyyy-MM-dd"),
                Shifts = dayShifts
            });
        }

        return new WeeklyScheduleGridDto
        {
            WeekStart = weekStart.ToString("yyyy-MM-dd"),
            WeekEnd = weekEnd.ToString("yyyy-MM-dd"),
            Days = days
        };
    }

    public async Task<PagedResult<ScheduleRegistrationListItemDto>> GetPagedRegistrationsAsync(
        string? search,
        string? status,
        string? position,
        DateOnly? fromDate,
        DateOnly? toDate,
        int pageIndex,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        var query = from s in DbSet.AsNoTracking()
                    join e in Context.Employees.AsNoTracking() on s.EmployeeId equals e.Id
                    join u in Context.Users.AsNoTracking() on e.UserId equals u.Id
                    join sh in Context.ShiftDefinitions.AsNoTracking() on s.ShiftId equals sh.Id
                    join att in Context.EmployeeAttendanceRecords.AsNoTracking() on s.Id equals att.WorkScheduleId into attGroup
                    from att in attGroup.DefaultIfEmpty()
                    where !e.IsDeleted
                    select new
                    {
                        ScheduleId = s.Id,
                        s.EmployeeId,
                        EmployeeName = u.FullName,
                        EmployeeCode = e.EmployeeCode,
                        AvatarUrl = u.AvatarUrl,
                        e.Position,
                        s.ShiftId,
                        ShiftName = sh.Name,
                        sh.StartTime,
                        sh.EndTime,
                        sh.MaxEmployees,
                        s.WorkDate,
                        s.Status,
                        s.RegisteredAt,
                        s.ApprovedAt,
                        s.RejectedAt,
                        s.RejectionReason,
                        HasAttendance = att != null,
                        CheckInAt = att != null ? att.CheckInAt : null,
                        CheckOutAt = att != null ? att.CheckOutAt : null,
                        LateMinutes = att != null ? att.LateMinutes : 0,
                        EarlyLeaveMinutes = att != null ? att.EarlyLeaveMinutes : 0,
                        s.Note,
                        ApprovedCountInShift = DbSet.AsNoTracking().Count(x =>
                            x.ShiftId == s.ShiftId &&
                            x.WorkDate == s.WorkDate &&
                            (x.Status == ScheduleStatus.Approved || x.Status == ScheduleStatus.Completed))
                    };

        if (!string.IsNullOrWhiteSpace(status) && !string.Equals(status, "ALL", StringComparison.OrdinalIgnoreCase))
        {
            var normalizedStatus = status.Trim().ToUpperInvariant();
            query = query.Where(x => x.Status == normalizedStatus);
        }

        if (!string.IsNullOrWhiteSpace(position) && !string.Equals(position, "ALL", StringComparison.OrdinalIgnoreCase))
        {
            var normalizedPos = position.Trim().ToUpperInvariant();
            query = query.Where(x => x.Position.ToUpper() == normalizedPos);
        }

        if (fromDate.HasValue)
        {
            query = query.Where(x => x.WorkDate >= fromDate.Value);
        }

        if (toDate.HasValue)
        {
            query = query.Where(x => x.WorkDate <= toDate.Value);
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var pattern = $"%{search.Trim()}%";
            query = query.Where(x =>
                EF.Functions.ILike(x.EmployeeName, pattern) ||
                EF.Functions.ILike(x.EmployeeCode, pattern) ||
                EF.Functions.ILike(x.ShiftName, pattern));
        }

        var totalCount = await query.CountAsync(cancellationToken);

        var rows = await query
            .OrderBy(x =>
                x.Status == ScheduleStatus.Registered ? 0 :
                (x.Status == ScheduleStatus.Cancelled || x.Status == ScheduleStatus.Rejected) ? 1 :
                !x.HasAttendance ? 2 : 3)
            .ThenByDescending(x => x.RegisteredAt)
            .ThenByDescending(x => x.WorkDate)
            .Skip((pageIndex - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        var items = rows.Select(r => new ScheduleRegistrationListItemDto
        {
            ScheduleId = r.ScheduleId,
            EmployeeId = r.EmployeeId,
            EmployeeName = r.EmployeeName,
            EmployeeCode = r.EmployeeCode,
            AvatarUrl = r.AvatarUrl,
            Position = r.Position,
            ShiftId = r.ShiftId,
            ShiftName = r.ShiftName,
            StartTime = r.StartTime.ToString("HH:mm"),
            EndTime = r.EndTime.ToString("HH:mm"),
            MaxEmployees = r.MaxEmployees,
            ApprovedCountInShift = r.ApprovedCountInShift,
            WorkDate = r.WorkDate.ToString("yyyy-MM-dd"),
            Status = r.Status,
            RegisteredAt = r.RegisteredAt.ToString("yyyy-MM-ddTHH:mm:ssZ"),
            ApprovedAt = r.ApprovedAt?.ToString("yyyy-MM-ddTHH:mm:ssZ"),
            RejectedAt = r.RejectedAt?.ToString("yyyy-MM-ddTHH:mm:ssZ"),
            RejectionReason = r.RejectionReason,
            HasAttendance = r.HasAttendance,
            CheckInAt = r.CheckInAt?.ToString("yyyy-MM-ddTHH:mm:ssZ"),
            CheckOutAt = r.CheckOutAt?.ToString("yyyy-MM-ddTHH:mm:ssZ"),
            LateMinutes = r.LateMinutes,
            EarlyLeaveMinutes = r.EarlyLeaveMinutes,
            Note = r.Note
        }).ToList();

        return new PagedResult<ScheduleRegistrationListItemDto>(items, totalCount, pageIndex, pageSize);
    }

    public async Task<PagedResult<WeeklyScheduleRegistrationListItemDto>> GetPagedWeeklyRegistrationsAsync(
        string? search,
        string? status,
        string? position,
        DateOnly? fromDate,
        DateOnly? toDate,
        int pageIndex,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        var baseQuery = from s in DbSet.AsNoTracking()
                        join e in Context.Employees.AsNoTracking() on s.EmployeeId equals e.Id
                        join u in Context.Users.AsNoTracking() on e.UserId equals u.Id
                        join sh in Context.ShiftDefinitions.AsNoTracking() on s.ShiftId equals sh.Id
                        where !e.IsDeleted
                        select new
                        {
                            ScheduleId = s.Id,
                            s.EmployeeId,
                            EmployeeName = u.FullName,
                            EmployeeCode = e.EmployeeCode,
                            AvatarUrl = u.AvatarUrl,
                            e.Position,
                            ShiftName = sh.Name,
                            sh.StartTime,
                            s.WorkDate,
                            s.Status,
                            s.RegisteredAt
                        };

        if (!string.IsNullOrWhiteSpace(position) && !string.Equals(position, "ALL", StringComparison.OrdinalIgnoreCase))
        {
            var normalizedPos = position.Trim().ToUpperInvariant();
            baseQuery = baseQuery.Where(x => x.Position.ToUpper() == normalizedPos);
        }

        if (fromDate.HasValue)
        {
            baseQuery = baseQuery.Where(x => x.WorkDate >= fromDate.Value);
        }

        if (toDate.HasValue)
        {
            baseQuery = baseQuery.Where(x => x.WorkDate <= toDate.Value);
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var pattern = $"%{search.Trim()}%";
            baseQuery = baseQuery.Where(x =>
                EF.Functions.ILike(x.EmployeeName, pattern) ||
                EF.Functions.ILike(x.EmployeeCode, pattern));
        }

        var rawRows = await baseQuery.ToListAsync(cancellationToken);

        static DateOnly GetMondayOfWeek(DateOnly d)
        {
            var diff = (7 + (d.DayOfWeek - DayOfWeek.Monday)) % 7;
            return d.AddDays(-diff);
        }

        var grouped = rawRows
            .GroupBy(r => new { r.EmployeeId, WeekStart = GetMondayOfWeek(r.WorkDate) })
            .Select(g =>
            {
                var first = g.First();
                var weekStart = g.Key.WeekStart;
                var weekEnd = weekStart.AddDays(6);

                var pendingCount = g.Count(x => x.Status == ScheduleStatus.Registered);
                var approvedCount = g.Count(x => x.Status == ScheduleStatus.Approved || x.Status == ScheduleStatus.Completed);
                var rejectedCount = g.Count(x => x.Status == ScheduleStatus.Rejected);
                var cancelledCount = g.Count(x => x.Status == ScheduleStatus.Cancelled);

                var weeklyStatus =
                    pendingCount > 0 ? ScheduleStatus.Registered :
                    approvedCount > 0 ? ScheduleStatus.Approved :
                    rejectedCount > 0 ? ScheduleStatus.Rejected :
                    ScheduleStatus.Cancelled;

                var repScheduleId =
                    g.FirstOrDefault(x => x.Status == ScheduleStatus.Registered)?.ScheduleId
                    ?? first.ScheduleId;

                var activeForSummary = g.Where(x => x.Status != ScheduleStatus.Cancelled).ToList();
                var summarySource = activeForSummary.Count > 0 ? activeForSummary : [.. g];
                var shiftSummary = string.Join(", ",
                    summarySource
                        .GroupBy(x => new { x.ShiftName, x.StartTime })
                        .OrderBy(sg => sg.Key.StartTime)
                        .Select(sg => $"{sg.Key.ShiftName} ({sg.Count()})"));

                var submittedAt = g.Max(x => x.RegisteredAt);

                return new
                {
                    Dto = new WeeklyScheduleRegistrationListItemDto
                    {
                        RepresentativeScheduleId = repScheduleId,
                        EmployeeId = first.EmployeeId,
                        EmployeeName = first.EmployeeName,
                        EmployeeCode = first.EmployeeCode,
                        AvatarUrl = first.AvatarUrl,
                        Position = first.Position,
                        WeekStart = weekStart.ToString("yyyy-MM-dd"),
                        WeekEnd = weekEnd.ToString("yyyy-MM-dd"),
                        TotalShifts = activeForSummary.Count > 0 ? activeForSummary.Count : g.Count(),
                        PendingCount = pendingCount,
                        ApprovedCount = approvedCount,
                        RejectedCount = rejectedCount,
                        CancelledCount = cancelledCount,
                        ShiftSummary = shiftSummary,
                        Status = weeklyStatus,
                        SubmittedAt = submittedAt.ToString("yyyy-MM-ddTHH:mm:ssZ")
                    },
                    SubmittedAtDt = submittedAt,
                    WeekStartDate = weekStart
                };
            })
            .AsEnumerable();

        if (!string.IsNullOrWhiteSpace(status) && !string.Equals(status, "ALL", StringComparison.OrdinalIgnoreCase))
        {
            var normalizedStatus = status.Trim().ToUpperInvariant();
            grouped = grouped.Where(x => x.Dto.Status == normalizedStatus);
        }

        var ordered = grouped
            .OrderBy(x =>
                x.Dto.PendingCount > 0 ? 0 :
                x.Dto.Status == ScheduleStatus.Approved ? 1 : 2)
            .ThenByDescending(x => x.SubmittedAtDt)
            .ThenByDescending(x => x.WeekStartDate)
            .ToList();

        var totalCount = ordered.Count;
        var items = ordered
            .Skip((pageIndex - 1) * pageSize)
            .Take(pageSize)
            .Select(x => x.Dto)
            .ToList();

        return new PagedResult<WeeklyScheduleRegistrationListItemDto>(items, totalCount, pageIndex, pageSize);
    }

    public async Task<WorkScheduleStatusDto?> GetStatusDtoByIdAsync(
        Guid scheduleId,
        CancellationToken cancellationToken = default)
    {
        return await Context.EmployeeWorkSchedules
            .AsNoTracking()
            .Where(s => s.Id == scheduleId)
            .Select(s => new WorkScheduleStatusDto
            {
                Id = s.Id,
                Status = s.Status
            })
            .FirstOrDefaultAsync(cancellationToken);
    }
}
