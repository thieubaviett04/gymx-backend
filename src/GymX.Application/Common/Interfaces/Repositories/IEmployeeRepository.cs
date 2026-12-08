using GymX.Application.Modules.Employees.DTOs.Response;
using GymX.Domain.Common.Models;
using GymX.Domain.Entities.Employees;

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
    Task<EmployeeProfileDto?> GetProfileByUserIdAsync(Guid userId, CancellationToken cancellationToken = default);
    Task<List<Employee>> GetActiveByIdsAsync(IEnumerable<Guid> ids, CancellationToken cancellationToken = default);
    Task<PagedResult<EmployeeCheckinItemDto>> GetEmployeeCheckinsPagedAsync(
        Guid employeeId,
        int pageIndex,
        int pageSize,
        DateOnly? fromDate = null,
        DateOnly? toDate = null,
        string? status = null,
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
}
