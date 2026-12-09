using GymX.Application.Common.Interfaces;
using GymX.Application.Common.Interfaces.Repositories;
using GymX.Application.Modules.Employees.DTOs.Response;
using GymX.Domain.Common.Models;
using MediatR;

namespace GymX.Application.Modules.Employees.Queries.GetMyCheckinById;

public class GetMyCheckinByIdQueryHandler(
    ICurrentUserService currentUserService,
    IEmployeeRepository employeeRepository)
    : IRequestHandler<GetMyCheckinByIdQuery, Result<EmployeeCheckinItemDto>>
{
    public async Task<Result<EmployeeCheckinItemDto>> Handle(
        GetMyCheckinByIdQuery request,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrEmpty(currentUserService.UserId) || !Guid.TryParse(currentUserService.UserId, out var userId))
        {
            return Result.Failure<EmployeeCheckinItemDto>(
                Error.Unauthorized("Auth.Unauthorized", "Vui lòng đăng nhập để xem chi tiết chấm công."));
        }

        var employee = await employeeRepository.GetByUserIdAsync(userId, cancellationToken);
        if (employee is null || employee.IsDeleted)
        {
            return Result.Failure<EmployeeCheckinItemDto>(
                Error.NotFound("Employee.NotFound", "Không tìm thấy hồ sơ nhân viên của bạn."));
        }

        var record = await employeeRepository.GetEmployeeCheckinByIdAsync(request.AttendanceId, cancellationToken);
        if (record is null || record.EmployeeId != employee.Id)
        {
            return Result.Failure<EmployeeCheckinItemDto>(
                Error.NotFound("Attendance.NotFound", "Không tìm thấy phiên chấm công của bạn."));
        }

        return Result.Success(record);
    }
}
