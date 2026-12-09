using GymX.Application.Common.Interfaces.Repositories;
using GymX.Application.Modules.Employees.DTOs.Response;
using GymX.Application.Common.Interfaces;
using GymX.Domain.Common.Models;
using GymX.Domain.Constants;
using GymX.Domain.Errors;
using MediatR;

namespace GymX.Application.Modules.Employees.Commands.AttendanceCheck;

public sealed class ManualCheckAttendanceCommandHandler(
    IEmployeeRepository employeeRepository,
    IUserRepository userRepository,
    IAttendanceCheckService attendanceCheckService)
    : IRequestHandler<ManualCheckAttendanceCommand, Result<AttendanceCheckResultDto>>
{
    public async Task<Result<AttendanceCheckResultDto>> Handle(
        ManualCheckAttendanceCommand command,
        CancellationToken cancellationToken)
    {
        var employee = await employeeRepository.GetByIdAsync(command.EmployeeId, cancellationToken);
        if (employee is null || employee.IsDeleted)
        {
            return Result.Failure<AttendanceCheckResultDto>(EmployeeFaceErrors.EmployeeNotFound);
        }

        if (employee.EmploymentStatus != EmployeeStatus.Active)
        {
            return Result.Failure<AttendanceCheckResultDto>(
                Error.Validation(EmployeeErrors.Inactive.Code, "Nhân viên hiện không ở trạng thái đang làm việc."));
        }

        var user = await userRepository.GetByIdAsync(employee.UserId, cancellationToken);
        if (user is null)
        {
            return Result.Failure<AttendanceCheckResultDto>(EmployeeFaceErrors.EmployeeNotFound);
        }

        return await attendanceCheckService.ProcessCheckAsync(
            employee,
            user,
            AttendanceMethod.Manual,
            confidence: null,
            note: command.Note?.Trim(),
            cancellationToken);
    }
}
