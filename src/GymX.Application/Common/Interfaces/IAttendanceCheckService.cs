using GymX.Application.Modules.Employees.DTOs.Response;
using GymX.Domain.Common.Models;
using GymX.Domain.Entities.Employees;
using GymX.Domain.Entities.Identity;

namespace GymX.Application.Common.Interfaces;

public interface IAttendanceCheckService
{
    Task<Result<AttendanceCheckResultDto>> ProcessCheckAsync(
        Employee employee,
        User user,
        string method,
        double? confidence = null,
        string? note = null,
        CancellationToken cancellationToken = default);
}
