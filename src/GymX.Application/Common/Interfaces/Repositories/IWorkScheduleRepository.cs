using GymX.Application.Modules.Schedules.DTOs.Response;
using GymX.Domain.Common.Models;
using GymX.Domain.Entities.Attendance;

namespace GymX.Application.Common.Interfaces.Repositories;

public interface IWorkScheduleRepository : IGenericRepository<EmployeeWorkSchedule>
{
    Task<bool> ExistsDuplicateAsync(Guid employeeId, Guid shiftId, DateOnly workDate, CancellationToken cancellationToken = default);
    Task<bool> HasActiveScheduleOnDateAsync(Guid employeeId, DateOnly workDate, CancellationToken cancellationToken = default);
    Task<EmployeeWorkSchedule?> GetExistingEntryAsync(Guid employeeId, Guid shiftId, DateOnly workDate, CancellationToken cancellationToken = default);
    Task<bool> HasAttendanceRecordAsync(Guid workScheduleId, CancellationToken cancellationToken = default);
    Task<int> CountApprovedByShiftAndDateAsync(Guid shiftId, DateOnly workDate, CancellationToken cancellationToken = default);
    Task<WeeklyScheduleGridDto> GetWeeklyGridAsync(DateOnly weekStart, bool includeCancelled = false, Guid? employeeId = null, CancellationToken cancellationToken = default);
    Task<PagedResult<ScheduleRegistrationListItemDto>> GetPagedRegistrationsAsync(
        string? search,
        string? status,
        string? position,
        DateOnly? fromDate,
        DateOnly? toDate,
        int pageIndex,
        int pageSize,
        CancellationToken cancellationToken = default);
    Task<PagedResult<WeeklyScheduleRegistrationListItemDto>> GetPagedWeeklyRegistrationsAsync(
        string? search,
        string? status,
        string? position,
        DateOnly? fromDate,
        DateOnly? toDate,
        int pageIndex,
        int pageSize,
        CancellationToken cancellationToken = default);
    Task<List<EmployeeWorkSchedule>> GetByIdsAsync(IEnumerable<Guid> ids, CancellationToken cancellationToken = default);
    Task<WorkScheduleStatusDto?> GetStatusDtoByIdAsync(Guid scheduleId, CancellationToken cancellationToken = default);
}
