using GymX.Application.Modules.Employees.DTOs.Response;
using GymX.Domain.Common.Models;
using GymX.Domain.Entities.Attendance;
using GymX.Domain.Entities.Employees;
using GymX.Domain.Entities.Identity;

namespace GymX.Application.Common.Interfaces.Repositories;

public interface IEmployeeRepository : IGenericRepository<Employee>
{
    Task<Employee?> GetByUserIdAsync(Guid userId, CancellationToken cancellationToken = default);
    Task<Employee?> GetByNationalIdAsync(string nationalId, CancellationToken cancellationToken = default);
    Task<Employee?> GetByEmployeeCodeAsync(string employeeCode, CancellationToken cancellationToken = default);
    Task<string> GenerateNextEmployeeCodeAsync(CancellationToken cancellationToken = default);
    Task<PagedResult<EmployeeSummaryDto>> GetEmployeesPagedAsync(
        string? search,
        string? position,
        string? status,
        int pageIndex,
        int pageSize,
        bool? hasFaceEnrolled = null,
        CancellationToken cancellationToken = default);
    Task<EmployeeDetailDto?> GetEmployeeDetailByIdAsync(Guid employeeId, CancellationToken cancellationToken = default);
    Task<EmployeeFaceDetailDto?> GetEmployeeFaceDetailAsync(Guid employeeId, CancellationToken cancellationToken = default);
    Task<EmployeeFaceDetailDto?> GetEmployeeFaceDetailByCodeAsync(string employeeCode, CancellationToken cancellationToken = default);
    Task<EmployeeProfileDto?> GetProfileByUserIdAsync(Guid userId, CancellationToken cancellationToken = default);
    Task<List<Employee>> GetActiveByIdsAsync(IEnumerable<Guid> ids, CancellationToken cancellationToken = default);
    Task<List<EmployeeLookupDto>> GetActiveLookupAsync(string? positions = null, CancellationToken cancellationToken = default);
    Task<(Guid UserId, string FullName)?> ResolvePerformerAsync(Guid idOrUserId, CancellationToken cancellationToken = default);
    Task<(Guid? UserId, string Name)?> ResolveActorAsync(
        Guid? requestedEmployeeOrUserId,
        string? currentUserId,
        string? fallbackName,
        CancellationToken cancellationToken = default);
    Task<PagedResult<EmployeeCheckinItemDto>> GetEmployeeCheckinsPagedAsync(
        Guid employeeId,
        int pageIndex,
        int pageSize,
        DateOnly? fromDate = null,
        DateOnly? toDate = null,
        string? status = null,
        string? search = null,
        CancellationToken cancellationToken = default);
    Task<PagedResult<EmployeeCheckinItemDto>> GetAllEmployeeCheckinsPagedAsync(
        string? search,
        Guid? employeeId,
        string? position,
        string? status,
        DateOnly? fromDate,
        DateOnly? toDate,
        int pageIndex,
        int pageSize,
        CancellationToken cancellationToken = default);
    Task<EmployeeCheckinItemDto?> GetEmployeeCheckinByIdAsync(
        Guid attendanceId,
        CancellationToken cancellationToken = default);
    Task<List<(Employee Employee, User User, FaceData FaceData)>> GetActiveEmployeesWithFaceAsync(
        CancellationToken cancellationToken = default);
    Task<List<(EmployeeWorkSchedule Schedule, ShiftDefinition Shift, EmployeeAttendanceRecord? Record)>> GetApprovedSchedulesWithAttendanceAsync(
        Guid employeeId,
        DateOnly workDate,
        CancellationToken cancellationToken = default);
    Task<(EmployeeAttendanceRecord Record, EmployeeWorkSchedule Schedule, ShiftDefinition Shift, Employee Employee, User User)?> GetAttendanceRecordDetailForUpdateAsync(
        Guid attendanceId,
        CancellationToken cancellationToken = default);
    Task AddAttendanceRecordAsync(
        EmployeeAttendanceRecord record,
        CancellationToken cancellationToken = default);
    void UpdateAttendanceRecord(EmployeeAttendanceRecord record);
}
