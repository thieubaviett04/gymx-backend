using GymX.Application.Common.Interfaces.Repositories;
using GymX.Application.Modules.Employees.DTOs.Response;
using GymX.Domain.Common.Models;
using GymX.Domain.Constants;
using GymX.Domain.Entities.Attendance;
using GymX.Domain.Entities.Employees;
using GymX.Domain.Entities.Identity;
using GymX.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace GymX.Infrastructure.Repositories;

public class EmployeeRepository(ApplicationDbContext context) : GenericRepository<Employee>(context), IEmployeeRepository
{
    public Task<Employee?> GetByUserIdAsync(Guid userId, CancellationToken cancellationToken = default)
        => DbSet.FirstOrDefaultAsync(e => e.UserId == userId && !e.IsDeleted, cancellationToken);

    public Task<EmployeeProfileDto?> GetProfileByUserIdAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        return DbSet
            .AsNoTracking()
            .Where(e => e.UserId == userId && !e.IsDeleted)
            .Select(e => new EmployeeProfileDto
            {
                EmployeeCode = e.EmployeeCode,
                Position = e.Position,
                HiredAt = e.HiredAt,
                NationalId = e.NationalId,
                EmploymentStatus = e.EmploymentStatus
            })
            .FirstOrDefaultAsync(cancellationToken);
    }

    public Task<Employee?> GetByNationalIdAsync(string nationalId, CancellationToken cancellationToken = default)
        => DbSet.FirstOrDefaultAsync(e => e.NationalId == nationalId && !e.IsDeleted, cancellationToken);

    public Task<Employee?> GetByEmployeeCodeAsync(string employeeCode, CancellationToken cancellationToken = default)
        => DbSet.FirstOrDefaultAsync(e => e.EmployeeCode == employeeCode && !e.IsDeleted, cancellationToken);

    public async Task<string> GenerateNextEmployeeCodeAsync(CancellationToken cancellationToken = default)
    {
        var latestCode = await DbSet
            .IgnoreQueryFilters()
            .Where(e => e.EmployeeCode.StartsWith("NV"))
            .OrderByDescending(e => e.EmployeeCode)
            .Select(e => e.EmployeeCode)
            .FirstOrDefaultAsync(cancellationToken);

        if (!string.IsNullOrEmpty(latestCode) && int.TryParse(latestCode[2..], out var num))
        {
            return $"NV{(num + 1):D4}";
        }

        var latestEmpCode = await DbSet
            .IgnoreQueryFilters()
            .Where(e => e.EmployeeCode.StartsWith("EMP"))
            .OrderByDescending(e => e.EmployeeCode)
            .Select(e => e.EmployeeCode)
            .FirstOrDefaultAsync(cancellationToken);

        if (!string.IsNullOrEmpty(latestEmpCode) && int.TryParse(latestEmpCode[3..], out var empNum))
        {
            return $"NV{(empNum + 1):D4}";
        }

        return "NV0001";
    }

    public async Task<PagedResult<EmployeeSummaryDto>> GetEmployeesPagedAsync(
        string? search,
        string? position,
        string? status,
        int pageIndex,
        int pageSize,
        bool? hasFaceEnrolled = null,
        CancellationToken cancellationToken = default)
    {
        var query = Context.Employees
            .AsNoTracking()
            .Where(e => !e.IsDeleted && e.Position != "ADMIN");

        if (!string.IsNullOrWhiteSpace(position))
        {
            var pos = position.Trim().ToUpperInvariant();
            query = query.Where(e => e.Position == pos);
        }

        if (!string.IsNullOrWhiteSpace(status))
        {
            var stat = status.Trim().ToUpperInvariant();
            query = query.Where(e => e.EmploymentStatus == stat);
        }

        if (hasFaceEnrolled.HasValue)
        {
            if (hasFaceEnrolled.Value)
            {
                query = query.Where(e => Context.FaceData.Any(f => f.UserId == e.UserId && f.Status == "ACTIVE" && f.ExternalFaceId != null));
            }
            else
            {
                query = query.Where(e => !Context.FaceData.Any(f => f.UserId == e.UserId && f.Status == "ACTIVE" && f.ExternalFaceId != null));
            }
        }

        var combinedQuery = from e in query
            join u in Context.Users.AsNoTracking() on e.UserId equals u.Id
            join t in Context.Trainers.AsNoTracking() on e.Id equals t.EmployeeId into trainers
            from t in trainers.DefaultIfEmpty()
            join s in Context.Specializations.AsNoTracking() on t.SpecializationId equals s.Id into specs
            from s in specs.DefaultIfEmpty()
            select new
            {
                Employee = e,
                User = u,
                Trainer = t,
                SpecializationName = s != null ? s.Name : null
            };

        if (!string.IsNullOrWhiteSpace(search))
        {
            var pattern = $"%{search.Trim()}%";
            combinedQuery = combinedQuery.Where(x =>
                EF.Functions.ILike(x.Employee.EmployeeCode, pattern) ||
                EF.Functions.ILike(x.User.FullName, pattern) ||
                (x.Employee.Nickname != null && EF.Functions.ILike(x.Employee.Nickname, pattern)) ||
                (x.User.Email != null && EF.Functions.ILike(x.User.Email, pattern)) ||
                (x.User.PhoneNumber != null && EF.Functions.ILike(x.User.PhoneNumber, pattern)) ||
                (x.Employee.NationalId != null && EF.Functions.ILike(x.Employee.NationalId, pattern)));
        }

        var totalCount = await combinedQuery.LongCountAsync(cancellationToken);

        var items = await combinedQuery
            .OrderByDescending(x => x.Employee.CreatedDate)
            .Skip((pageIndex - 1) * pageSize)
            .Take(pageSize)
            .Select(x => new EmployeeSummaryDto
            {
                Id = x.Employee.Id,
                UserId = x.User.Id,
                EmployeeCode = x.Employee.EmployeeCode,
                FullName = x.User.FullName,
                Email = x.User.Email ?? string.Empty,
                PhoneNumber = x.User.PhoneNumber,
                NationalId = x.Employee.NationalId,
                Nickname = x.Employee.Nickname,
                InternalNote = x.Employee.InternalNote,
                Position = x.Employee.Position,
                BaseSalaryRate = x.Employee.BaseSalaryRate,
                HiredAt = x.Employee.HiredAt,
                EmploymentStatus = x.Employee.EmploymentStatus,
                AccountStatus = x.User.Status,
                AvatarUrl = x.User.AvatarUrl,
                TrainerSpecialization = x.SpecializationName,
                TrainerExperienceYears = x.Trainer != null ? (short?)x.Trainer.ExperienceYears : null,
                TrainerPricePerSession = x.Trainer != null ? (decimal?)x.Trainer.PricePerSession : null,
                CreatedDate = x.Employee.CreatedDate,
                HasFaceEnrolled = Context.FaceData.Any(f => f.UserId == x.User.Id && f.Status == "ACTIVE" && f.ExternalFaceId != null)
            })
            .ToListAsync(cancellationToken);

        return new PagedResult<EmployeeSummaryDto>(items, totalCount, pageIndex, pageSize);
    }

    public async Task<EmployeeDetailDto?> GetEmployeeDetailByIdAsync(Guid employeeId, CancellationToken cancellationToken = default)
    {
        var query = from e in Context.Employees.AsNoTracking()
            where e.Id == employeeId && !e.IsDeleted && e.Position != "ADMIN"
            join u in Context.Users.AsNoTracking() on e.UserId equals u.Id
            join t in Context.Trainers.AsNoTracking() on e.Id equals t.EmployeeId into trainers
            from t in trainers.DefaultIfEmpty()
            join s in Context.Specializations.AsNoTracking() on t.SpecializationId equals s.Id into specs
            from s in specs.DefaultIfEmpty()
            select new EmployeeDetailDto
            {
                Id = e.Id,
                UserId = u.Id,
                EmployeeCode = e.EmployeeCode,
                FullName = u.FullName,
                Email = u.Email ?? string.Empty,
                PhoneNumber = u.PhoneNumber,
                NationalId = e.NationalId,
                Nickname = e.Nickname,
                InternalNote = e.InternalNote,
                Gender = u.Gender,
                DateOfBirth = u.DateOfBirth,
                Address = u.Address,
                Province = e.Province,
                Ward = e.Ward,
                AvatarUrl = u.AvatarUrl,
                Position = e.Position,
                BaseSalaryRate = e.BaseSalaryRate,
                HiredAt = e.HiredAt,
                EmploymentStatus = e.EmploymentStatus,
                AccountStatus = u.Status,
                HasFaceEnrolled = Context.FaceData.Any(f => f.UserId == u.Id && f.Status == "ACTIVE" && f.ExternalFaceId != null),
                IsDeleted = e.IsDeleted,
                CreatedDate = e.CreatedDate,
                TrainerInfo = t != null ? new TrainerDetailInfoDto
                {
                    TrainerId = t.Id,
                    SpecializationId = t.SpecializationId,
                    SpecializationName = s != null ? s.Name : string.Empty,
                    ExperienceYears = t.ExperienceYears,
                    PricePerSession = t.PricePerSession,
                    Description = t.Description,
                    RatingAvg = t.RatingAvg,
                    RatingCount = t.RatingCount
                } : null
            };

        return await query.FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<List<Employee>> GetActiveByIdsAsync(IEnumerable<Guid> ids, CancellationToken cancellationToken = default)
    {
        var idList = ids.ToList();
        return await DbSet
            .Where(e => idList.Contains(e.Id) && !e.IsDeleted && e.EmploymentStatus == EmployeeStatus.Active)
            .ToListAsync(cancellationToken);
    }

    private IQueryable<EmployeeCheckinItemDto> BuildAttendanceHistoryQuery(
        string? search = null,
        Guid? employeeId = null,
        Guid? attendanceId = null,
        string? position = null,
        string? status = null,
        DateOnly? fromDate = null,
        DateOnly? toDate = null)
    {
        var query = from r in Context.EmployeeAttendanceRecords.AsNoTracking()
            join ws in Context.EmployeeWorkSchedules.AsNoTracking() on r.WorkScheduleId equals ws.Id
            join emp in Context.Employees.AsNoTracking() on ws.EmployeeId equals emp.Id
            join u in Context.Users.AsNoTracking() on emp.UserId equals u.Id
            join s in Context.ShiftDefinitions.AsNoTracking() on ws.ShiftId equals s.Id into shifts
            from s in shifts.DefaultIfEmpty()
            join approver in Context.Users.AsNoTracking() on ws.ApprovedBy equals approver.Id into approvers
            from approver in approvers.DefaultIfEmpty()
            where !emp.IsDeleted
            select new
            {
                r,
                ws,
                emp,
                u,
                s,
                ApprovedByName = approver != null ? approver.FullName : null,
            };

        if (attendanceId.HasValue)
        {
            query = query.Where(x => x.r.Id == attendanceId.Value);
        }

        if (employeeId.HasValue)
        {
            query = query.Where(x => x.ws.EmployeeId == employeeId.Value);
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var pattern = $"%{search.Trim()}%";
            query = query.Where(x =>
                EF.Functions.ILike(x.u.FullName, pattern)
                || EF.Functions.ILike(x.emp.EmployeeCode, pattern)
                || (x.u.PhoneNumber != null && EF.Functions.ILike(x.u.PhoneNumber, pattern))
                || (x.u.Email != null && EF.Functions.ILike(x.u.Email, pattern))
                || (x.s != null && EF.Functions.ILike(x.s.Name, pattern)));
        }

        if (!string.IsNullOrWhiteSpace(position) && !position.Equals("ALL", StringComparison.OrdinalIgnoreCase))
        {
            var pos = position.Trim().ToUpperInvariant();
            query = query.Where(x => x.emp.Position == pos);
        }

        if (fromDate.HasValue)
        {
            query = query.Where(x => x.ws.WorkDate >= fromDate.Value);
        }

        if (toDate.HasValue)
        {
            query = query.Where(x => x.ws.WorkDate <= toDate.Value);
        }

        if (!string.IsNullOrWhiteSpace(status) && !status.Equals("ALL", StringComparison.OrdinalIgnoreCase))
        {
            var st = status.Trim().ToUpperInvariant();
            query = st switch
            {
                AttendanceStatus.Present => query.Where(x =>
                    x.r.Status != AttendanceStatus.Absent
                    && x.r.Status != AttendanceStatus.MissingCheckIn
                    && x.r.Status != AttendanceStatus.MissingCheckOut
                    && x.r.CheckInAt != null
                    && x.r.CheckOutAt != null
                    && x.r.LateMinutes <= 0
                    && x.r.EarlyLeaveMinutes <= 0),
                AttendanceStatus.Late => query.Where(x =>
                    x.r.Status != AttendanceStatus.Absent
                    && (x.r.Status == AttendanceStatus.Late
                        || (x.r.CheckInAt != null && x.r.CheckOutAt != null && x.r.LateMinutes > 0 && x.r.EarlyLeaveMinutes <= 0))),
                AttendanceStatus.EarlyLeave => query.Where(x =>
                    x.r.Status != AttendanceStatus.Absent
                    && (x.r.Status == AttendanceStatus.EarlyLeave
                        || (x.r.CheckOutAt != null && x.r.EarlyLeaveMinutes > 0 && x.r.LateMinutes <= 0))),
                AttendanceStatus.LateAndEarlyLeave => query.Where(x =>
                    x.r.Status != AttendanceStatus.Absent
                    && (x.r.Status == AttendanceStatus.LateAndEarlyLeave
                        || (x.r.LateMinutes > 0 && x.r.EarlyLeaveMinutes > 0))),
                AttendanceStatus.MissingCheckOut => query.Where(x =>
                    x.r.Status != AttendanceStatus.Absent
                    && (x.r.Status == AttendanceStatus.MissingCheckOut
                        || (x.r.CheckInAt != null && x.r.CheckOutAt == null))),
                AttendanceStatus.MissingCheckIn => query.Where(x =>
                    x.r.Status == AttendanceStatus.MissingCheckIn
                    || (x.r.CheckInAt == null && x.r.CheckOutAt == null && x.r.Status != AttendanceStatus.Absent)),
                AttendanceStatus.Absent => query.Where(x => x.r.Status == AttendanceStatus.Absent),
                _ => query.Where(x => x.r.Status == st),
            };
        }

        return query
            .OrderByDescending(x => x.r.CheckOutAt.HasValue || x.r.CheckInAt.HasValue)
            .ThenByDescending(x => x.r.LastModifiedDate ?? x.r.CreatedDate)
            .ThenByDescending(x => x.ws.WorkDate)
            .ThenByDescending(x => x.r.CheckOutAt ?? x.r.CheckInAt ?? x.r.CreatedDate)
            .Select(x => new EmployeeCheckinItemDto
            {
                Id = x.r.Id,
                WorkScheduleId = x.ws.Id,
                EmployeeId = x.emp.Id,
                EmployeeCode = x.emp.EmployeeCode,
                EmployeeName = x.u.FullName,
                EmployeePhone = x.u.PhoneNumber,
                EmployeeEmail = x.u.Email,
                EmployeeAvatarUrl = x.u.AvatarUrl,
                Position = x.emp.Position,
                WorkDate = x.ws.WorkDate,
                ShiftId = x.ws.ShiftId,
                ShiftName = x.s != null ? x.s.Name : string.Empty,
                ShiftCode = x.s != null ? x.s.Code : null,
                ShiftStartTime = x.s != null ? x.s.StartTime : null,
                ShiftEndTime = x.s != null ? x.s.EndTime : null,
                ShiftColor = x.s != null ? x.s.Color : null,
                CheckInAt = x.r.CheckInAt,
                CheckOutAt = x.r.CheckOutAt,
                CheckInMethod = x.r.CheckInMethod,
                CheckOutMethod = x.r.CheckOutMethod,
                LateMinutes = x.r.LateMinutes,
                EarlyLeaveMinutes = x.r.EarlyLeaveMinutes,
                Status = x.r.Status,
                RawStatus = x.r.Status,
                ScheduleStatus = x.ws.Status,
                Note = x.r.Note,
                ScheduleNote = x.ws.Note,
                ApprovedByName = x.ApprovedByName,
                ApprovedAt = x.ws.ApprovedAt,
                CreatedDate = x.r.CreatedDate,
                LastModifiedDate = x.r.LastModifiedDate,
            });
    }

    private static EmployeeCheckinItemDto EnrichAttendanceItem(EmployeeCheckinItemDto item)
    {
        if (item.ShiftStartTime.HasValue && item.ShiftEndTime.HasValue)
        {
            var start = item.ShiftStartTime.Value;
            var end = item.ShiftEndTime.Value;
            var diff = (int)Math.Round((end.ToTimeSpan() - start.ToTimeSpan()).TotalMinutes);
            if (diff <= 0) diff += 24 * 60;
            item.ScheduledMinutes = diff;
        }

        if (item.CheckInAt.HasValue && item.CheckOutAt.HasValue)
        {
            var actual = (int)Math.Max(0, Math.Round((item.CheckOutAt.Value - item.CheckInAt.Value).TotalMinutes));
            item.ActualWorkMinutes = actual;
            item.OvertimeMinutes = item.ScheduledMinutes > 0
                ? Math.Max(0, actual - item.ScheduledMinutes)
                : 0;
        }

        item.Status = ResolveNormalizedStatus(item);
        return item;
    }

    private static string ResolveNormalizedStatus(EmployeeCheckinItemDto item)
    {
        if (string.Equals(item.RawStatus, AttendanceStatus.Absent, StringComparison.OrdinalIgnoreCase))
        {
            return AttendanceStatus.Absent;
        }
        if (!item.CheckInAt.HasValue && !item.CheckOutAt.HasValue)
        {
            return string.IsNullOrWhiteSpace(item.RawStatus)
                ? AttendanceStatus.MissingCheckIn
                : item.RawStatus;
        }
        if (item.CheckInAt.HasValue && !item.CheckOutAt.HasValue)
        {
            return AttendanceStatus.MissingCheckOut;
        }
        if (item.LateMinutes > 0 && item.EarlyLeaveMinutes > 0)
        {
            return AttendanceStatus.LateAndEarlyLeave;
        }
        if (item.LateMinutes > 0)
        {
            return AttendanceStatus.Late;
        }
        if (item.EarlyLeaveMinutes > 0)
        {
            return AttendanceStatus.EarlyLeave;
        }

        return string.IsNullOrWhiteSpace(item.RawStatus) ? AttendanceStatus.Present : item.RawStatus;
    }

    public async Task<PagedResult<EmployeeCheckinItemDto>> GetEmployeeCheckinsPagedAsync(
        Guid employeeId,
        int pageIndex,
        int pageSize,
        DateOnly? fromDate = null,
        DateOnly? toDate = null,
        string? status = null,
        string? search = null,
        CancellationToken cancellationToken = default)
    {
        var query = BuildAttendanceHistoryQuery(
            search: search,
            employeeId: employeeId,
            status: status,
            fromDate: fromDate,
            toDate: toDate);

        var totalCount = await query.LongCountAsync(cancellationToken);
        var items = await query
            .Skip((pageIndex - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        foreach (var item in items) EnrichAttendanceItem(item);

        return new PagedResult<EmployeeCheckinItemDto>(items, totalCount, pageIndex, pageSize);
    }

    public async Task<PagedResult<EmployeeCheckinItemDto>> GetAllEmployeeCheckinsPagedAsync(
        string? search,
        Guid? employeeId,
        string? position,
        string? status,
        DateOnly? fromDate,
        DateOnly? toDate,
        int pageIndex,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        var query = BuildAttendanceHistoryQuery(
            search: search,
            employeeId: employeeId,
            position: position,
            status: status,
            fromDate: fromDate,
            toDate: toDate);

        var totalCount = await query.LongCountAsync(cancellationToken);
        var items = await query
            .Skip((pageIndex - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        foreach (var item in items) EnrichAttendanceItem(item);

        return new PagedResult<EmployeeCheckinItemDto>(items, totalCount, pageIndex, pageSize);
    }

    public async Task<EmployeeCheckinItemDto?> GetEmployeeCheckinByIdAsync(
        Guid attendanceId,
        CancellationToken cancellationToken = default)
    {
        var item = await BuildAttendanceHistoryQuery(attendanceId: attendanceId)
            .FirstOrDefaultAsync(cancellationToken);

        return item is null ? null : EnrichAttendanceItem(item);
    }

    public async Task<List<(Employee Employee, User User, FaceData FaceData)>> GetActiveEmployeesWithFaceAsync(
        CancellationToken cancellationToken = default)
    {
        var rows = await (from f in Context.FaceData
            join e in Context.Employees.AsNoTracking() on f.UserId equals e.UserId
            join u in Context.Users.AsNoTracking() on e.UserId equals u.Id
            where f.Status == "ACTIVE"
                && (!string.IsNullOrWhiteSpace(f.ExternalFaceId) || !string.IsNullOrWhiteSpace(f.FaceTemplate))
                && !e.IsDeleted
                && e.EmploymentStatus == EmployeeStatus.Active
            select new { Employee = e, User = u, FaceData = f })
            .ToListAsync(cancellationToken);

        return rows.Select(r => (r.Employee, r.User, r.FaceData)).ToList();
    }

    public async Task<List<(EmployeeWorkSchedule Schedule, ShiftDefinition Shift, EmployeeAttendanceRecord? Record)>> GetApprovedSchedulesWithAttendanceAsync(
        Guid employeeId,
        DateOnly workDate,
        CancellationToken cancellationToken = default)
    {
        var rows = await (from ws in Context.EmployeeWorkSchedules.AsNoTracking()
            join s in Context.ShiftDefinitions.AsNoTracking() on ws.ShiftId equals s.Id
            join r in Context.EmployeeAttendanceRecords on ws.Id equals r.WorkScheduleId into recs
            from r in recs.DefaultIfEmpty()
            where ws.EmployeeId == employeeId
                && ws.WorkDate == workDate
                && ws.Status == ScheduleStatus.Approved
            orderby s.StartTime
            select new { Schedule = ws, Shift = s, Record = r })
            .ToListAsync(cancellationToken);

        return rows.Select(x => (x.Schedule, x.Shift, (EmployeeAttendanceRecord?)x.Record)).ToList();
    }

    public async Task<(EmployeeAttendanceRecord Record, EmployeeWorkSchedule Schedule, ShiftDefinition Shift, Employee Employee, User User)?> GetAttendanceRecordDetailForUpdateAsync(
        Guid attendanceId,
        CancellationToken cancellationToken = default)
    {
        var row = await (from r in Context.EmployeeAttendanceRecords
            join ws in Context.EmployeeWorkSchedules.AsNoTracking() on r.WorkScheduleId equals ws.Id
            join s in Context.ShiftDefinitions.AsNoTracking() on ws.ShiftId equals s.Id
            join emp in Context.Employees.AsNoTracking() on ws.EmployeeId equals emp.Id
            join u in Context.Users.AsNoTracking() on emp.UserId equals u.Id
            where r.Id == attendanceId
            select new { Record = r, Schedule = ws, Shift = s, Employee = emp, User = u })
            .FirstOrDefaultAsync(cancellationToken);

        return row is null
            ? null
            : (row.Record, row.Schedule, row.Shift, row.Employee, row.User);
    }

    public async Task AddAttendanceRecordAsync(
        EmployeeAttendanceRecord record,
        CancellationToken cancellationToken = default)
    {
        await Context.EmployeeAttendanceRecords.AddAsync(record, cancellationToken);
    }

    public void UpdateAttendanceRecord(EmployeeAttendanceRecord record)
    {
        Context.EmployeeAttendanceRecords.Update(record);
    }

    public async Task<EmployeeFaceDetailDto?> GetEmployeeFaceDetailAsync(
        Guid employeeId,
        CancellationToken cancellationToken = default)
    {
        return await (
            from e in Context.Employees.AsNoTracking()
            join u in Context.Users.AsNoTracking() on e.UserId equals u.Id
            join f in Context.FaceData.AsNoTracking() on e.UserId equals f.UserId into faceGroup
            from f in faceGroup.DefaultIfEmpty()
            join enroller in Context.Users.AsNoTracking() on (f != null ? f.EnrolledBy : (Guid?)null) equals enroller.Id into enrollerGroup
            from enroller in enrollerGroup.DefaultIfEmpty()
            where e.Id == employeeId && !e.IsDeleted
            select new EmployeeFaceDetailDto
            {
                EmployeeId = e.Id,
                UserId = e.UserId,
                EmployeeCode = e.EmployeeCode,
                FullName = u.FullName,
                Position = e.Position,
                HasFaceEnrolled = f != null && f.Status == GymX.Domain.Constants.Identity.FaceDataStatus.Active,
                Status = f != null ? f.Status : "NOT_ENROLLED",
                Provider = f != null ? f.Provider : GymX.Domain.Constants.FaceDataProvider.FacePlusPlus,
                ExternalFaceId = f != null ? f.ExternalFaceId : null,
                EnrolledAt = f != null ? f.EnrolledAt : (DateTime?)null,
                EnrolledBy = f != null ? f.EnrolledBy : (Guid?)null,
                EnrolledByName = enroller != null ? enroller.FullName : null,
                UpdatedAt = f != null ? (f.LastModifiedDate ?? f.EnrolledAt) : (DateTime?)null
            })
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<EmployeeFaceDetailDto?> GetEmployeeFaceDetailByCodeAsync(
        string employeeCode,
        CancellationToken cancellationToken = default)
    {
        var normalizedCode = employeeCode.Trim().ToUpperInvariant();
        return await (
            from e in Context.Employees.AsNoTracking()
            join u in Context.Users.AsNoTracking() on e.UserId equals u.Id
            join f in Context.FaceData.AsNoTracking() on e.UserId equals f.UserId into faceGroup
            from f in faceGroup.DefaultIfEmpty()
            join enroller in Context.Users.AsNoTracking() on (f != null ? f.EnrolledBy : (Guid?)null) equals enroller.Id into enrollerGroup
            from enroller in enrollerGroup.DefaultIfEmpty()
            where e.EmployeeCode == normalizedCode && !e.IsDeleted
            select new EmployeeFaceDetailDto
            {
                EmployeeId = e.Id,
                UserId = e.UserId,
                EmployeeCode = e.EmployeeCode,
                FullName = u.FullName,
                Position = e.Position,
                HasFaceEnrolled = f != null && f.Status == GymX.Domain.Constants.Identity.FaceDataStatus.Active,
                Status = f != null ? f.Status : "NOT_ENROLLED",
                Provider = f != null ? f.Provider : GymX.Domain.Constants.FaceDataProvider.FacePlusPlus,
                ExternalFaceId = f != null ? f.ExternalFaceId : null,
                EnrolledAt = f != null ? f.EnrolledAt : (DateTime?)null,
                EnrolledBy = f != null ? f.EnrolledBy : (Guid?)null,
                EnrolledByName = enroller != null ? enroller.FullName : null,
                UpdatedAt = f != null ? (f.LastModifiedDate ?? f.EnrolledAt) : (DateTime?)null
            })
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<List<EmployeeLookupDto>> GetActiveLookupAsync(
        string? positions = null,
        CancellationToken cancellationToken = default)
    {
        var positionList = string.IsNullOrWhiteSpace(positions)
            ? []
            : positions
                .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Select(p => p.ToUpperInvariant())
                .Distinct()
                .ToList();

        var query = from e in Context.Employees.AsNoTracking()
                    join u in Context.Users.AsNoTracking() on e.UserId equals u.Id
                    join t in Context.Trainers.AsNoTracking() on e.Id equals t.EmployeeId into trainers
                    from t in trainers.DefaultIfEmpty()
                    where !e.IsDeleted
                        && !u.IsDeleted
                        && e.Position != "ADMIN"
                        && e.EmploymentStatus == EmployeeStatus.Active
                        && u.Status == AccountStatus.Active
                    select new
                    {
                        Employee = e,
                        User = u,
                        Trainer = t
                    };

        if (positionList.Count > 0)
        {
            query = query.Where(x => positionList.Contains(x.Employee.Position));
        }

        return await query
            .OrderBy(x => x.User.FullName)
            .Select(x => new EmployeeLookupDto
            {
                Id = x.Employee.Id,
                UserId = x.User.Id,
                EmployeeCode = x.Employee.EmployeeCode,
                FullName = x.User.FullName,
                Nickname = x.Employee.Nickname,
                Position = x.Employee.Position,
                EmploymentStatus = x.Employee.EmploymentStatus,
                TrainerId = x.Trainer != null ? x.Trainer.Id : null,
                TrainerPricePerSession = x.Trainer != null ? x.Trainer.PricePerSession : null
            })
            .ToListAsync(cancellationToken);
    }

    public async Task<(Guid UserId, string FullName)?> ResolvePerformerAsync(
        Guid idOrUserId,
        CancellationToken cancellationToken = default)
    {
        var userInfo = await Context.Users
            .AsNoTracking()
            .Where(u => u.Id == idOrUserId && !u.IsDeleted)
            .Select(u => new { u.Id, u.FullName })
            .FirstOrDefaultAsync(cancellationToken);

        if (userInfo is not null)
        {
            return (userInfo.Id, userInfo.FullName);
        }

        var employeeUserInfo = await (
            from e in Context.Employees.AsNoTracking()
            join u in Context.Users.AsNoTracking() on e.UserId equals u.Id
            where e.Id == idOrUserId && !e.IsDeleted && !u.IsDeleted
            select new { u.Id, u.FullName })
            .FirstOrDefaultAsync(cancellationToken);

        return employeeUserInfo is null ? null : (employeeUserInfo.Id, employeeUserInfo.FullName);
    }

    public async Task<(Guid? UserId, string Name)?> ResolveActorAsync(
        Guid? requestedEmployeeOrUserId,
        string? currentUserId,
        string? fallbackName,
        CancellationToken cancellationToken = default)
    {
        if (requestedEmployeeOrUserId.HasValue)
        {
            var resolvedPerformer = await ResolvePerformerAsync(requestedEmployeeOrUserId.Value, cancellationToken);
            return resolvedPerformer is null
                ? null
                : (resolvedPerformer.Value.UserId, resolvedPerformer.Value.FullName);
        }

        var parsedCurrentUserId = Guid.TryParse(currentUserId, out var userId) ? userId : (Guid?)null;
        var actorName = string.IsNullOrWhiteSpace(fallbackName) ? "System" : fallbackName;
        if (parsedCurrentUserId.HasValue)
        {
            var currentPerformer = await ResolvePerformerAsync(parsedCurrentUserId.Value, cancellationToken);
            if (currentPerformer is not null)
            {
                actorName = currentPerformer.Value.FullName;
            }
        }

        return (parsedCurrentUserId, actorName);
    }
}
