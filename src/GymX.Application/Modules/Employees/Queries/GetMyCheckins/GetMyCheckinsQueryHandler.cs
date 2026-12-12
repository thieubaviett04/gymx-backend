using GymX.Application.Common.Interfaces;
using GymX.Application.Common.Interfaces.Repositories;
using GymX.Application.Modules.Employees.DTOs.Response;
using GymX.Domain.Common.Models;
using MediatR;

namespace GymX.Application.Modules.Employees.Queries.GetMyCheckins;

public class GetMyCheckinsQueryHandler(
    ICurrentUserService currentUserService,
    IEmployeeRepository employeeRepository)
    : IRequestHandler<GetMyCheckinsQuery, Result<PagedResult<EmployeeCheckinItemDto>>>
{
    public async Task<Result<PagedResult<EmployeeCheckinItemDto>>> Handle(
        GetMyCheckinsQuery request,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrEmpty(currentUserService.UserId) || !Guid.TryParse(currentUserService.UserId, out var userId))
        {
            return Result.Failure<PagedResult<EmployeeCheckinItemDto>>(
                Error.Unauthorized("Auth.Unauthorized", "Vui lòng đăng nhập để xem lịch sử chấm công."));
        }

        var employee = await employeeRepository.GetByUserIdAsync(userId, cancellationToken);
        if (employee is null || employee.IsDeleted)
        {
            return Result.Failure<PagedResult<EmployeeCheckinItemDto>>(
                Error.NotFound("Employee.NotFound", "Không tìm thấy hồ sơ nhân viên của bạn."));
        }

        var paged = await employeeRepository.GetEmployeeCheckinsPagedAsync(
            employee.Id,
            request.PageIndex,
            request.PageSize,
            request.FromDate,
            request.ToDate,
            request.Status,
            request.Search,
            cancellationToken);

        return Result.Success(paged);
    }
}
