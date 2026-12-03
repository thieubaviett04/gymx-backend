using GymX.Application.Common.Interfaces.Repositories;
using GymX.Application.Modules.Employees.DTOs.Response;
using GymX.Domain.Common.Models;
using GymX.Domain.Constants;
using GymX.Domain.Entities.Employees;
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

    public async Task<PagedResult<EmployeeCheckinItemDto>> GetEmployeeCheckinsPagedAsync(
        Guid employeeId,
        int pageIndex,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        var query = from r in Context.EmployeeAttendanceRecords.AsNoTracking()
            join ws in Context.EmployeeWorkSchedules.AsNoTracking() on r.WorkScheduleId equals ws.Id
            join s in Context.ShiftDefinitions.AsNoTracking() on ws.ShiftId equals s.Id into shifts
            from s in shifts.DefaultIfEmpty()
            where ws.EmployeeId == employeeId
            orderby (r.CheckInAt ?? r.CreatedDate) descending
            select new EmployeeCheckinItemDto
            {
                Id = r.Id,
                WorkDate = ws.WorkDate,
                ShiftName = s != null ? s.Name : string.Empty,
                CheckInAt = r.CheckInAt,
                CheckOutAt = r.CheckOutAt,
                CheckInMethod = r.CheckInMethod,
                CheckOutMethod = r.CheckOutMethod,
                LateMinutes = r.LateMinutes,
                EarlyLeaveMinutes = r.EarlyLeaveMinutes,
                Status = r.Status,
                Note = r.Note
            };

        var totalCount = await query.LongCountAsync(cancellationToken);
        var items = await query
            .Skip((pageIndex - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        return new PagedResult<EmployeeCheckinItemDto>(items, totalCount, pageIndex, pageSize);
    }
}
