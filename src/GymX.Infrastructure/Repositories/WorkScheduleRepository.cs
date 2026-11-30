using GymX.Application.Common.Interfaces.Repositories;
using GymX.Application.Modules.Schedules.DTOs.Response;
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

    public Task<int> CountApprovedByShiftAndDateAsync(Guid shiftId, DateOnly workDate, CancellationToken cancellationToken = default)
    {
        return DbSet.CountAsync(s => s.ShiftId == shiftId && s.WorkDate == workDate && s.Status == ScheduleStatus.Approved, cancellationToken);
    }

    public Task<List<EmployeeWorkSchedule>> GetByIdsAsync(IEnumerable<Guid> ids, CancellationToken cancellationToken = default)
    {
        var idList = ids.ToList();
        return DbSet.Where(s => idList.Contains(s.Id)).ToListAsync(cancellationToken);
    }

    public async Task<WeeklyScheduleGridDto> GetWeeklyGridAsync(DateOnly weekStart, CancellationToken cancellationToken = default)
    {
        var weekEnd = weekStart.AddDays(6);

        var shifts = await Context.ShiftDefinitions
            .AsNoTracking()
            .Where(s => s.Status == "ACTIVE")
            .OrderBy(s => s.StartTime)
            .ToListAsync(cancellationToken);

        var schedules = await (from s in DbSet.AsNoTracking()
                               where s.WorkDate >= weekStart && s.WorkDate <= weekEnd && s.Status != ScheduleStatus.Cancelled
                               join e in Context.Employees.AsNoTracking() on s.EmployeeId equals e.Id
                               join u in Context.Users.AsNoTracking() on e.UserId equals u.Id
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
                        RegisteredAt = m.RegisteredAt.ToString("yyyy-MM-ddTHH:mm:ss"),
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
}
