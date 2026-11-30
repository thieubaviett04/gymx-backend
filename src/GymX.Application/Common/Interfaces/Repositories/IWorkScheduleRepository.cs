using GymX.Application.Modules.Schedules.DTOs.Response;
using GymX.Domain.Entities.Attendance;

namespace GymX.Application.Common.Interfaces.Repositories;

public interface IWorkScheduleRepository : IGenericRepository<EmployeeWorkSchedule>
{
    Task<bool> ExistsDuplicateAsync(Guid employeeId, Guid shiftId, DateOnly workDate, CancellationToken cancellationToken = default);
    Task<int> CountApprovedByShiftAndDateAsync(Guid shiftId, DateOnly workDate, CancellationToken cancellationToken = default);
    Task<WeeklyScheduleGridDto> GetWeeklyGridAsync(DateOnly weekStart, CancellationToken cancellationToken = default);
    Task<List<EmployeeWorkSchedule>> GetByIdsAsync(IEnumerable<Guid> ids, CancellationToken cancellationToken = default);
}
