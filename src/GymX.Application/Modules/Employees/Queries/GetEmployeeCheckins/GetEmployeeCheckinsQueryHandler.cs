using GymX.Application.Common.Interfaces.Repositories;
using GymX.Application.Modules.Employees.DTOs.Response;
using GymX.Domain.Common.Models;
using MediatR;

namespace GymX.Application.Modules.Employees.Queries.GetEmployeeCheckins;

public class GetEmployeeCheckinsQueryHandler(
    IEmployeeRepository employeeRepository)
    : IRequestHandler<GetEmployeeCheckinsQuery, Result<PagedResult<EmployeeCheckinItemDto>>>
{
    public async Task<Result<PagedResult<EmployeeCheckinItemDto>>> Handle(
        GetEmployeeCheckinsQuery request,
        CancellationToken cancellationToken)
    {
        var employee = await employeeRepository.GetByIdAsync(request.EmployeeId, cancellationToken);
        if (employee is null || employee.IsDeleted)
        {
            return Result.Failure<PagedResult<EmployeeCheckinItemDto>>(
                Error.NotFound("Employee.NotFound", "Không tìm thấy thông tin nhân viên."));
        }

        if (request.FromDate.HasValue && request.ToDate.HasValue && request.FromDate > request.ToDate)
        {
            return Result.Failure<PagedResult<EmployeeCheckinItemDto>>(
                Error.Validation("Attendance.InvalidDateRange", "Ngày bắt đầu không được lớn hơn ngày kết thúc."));
        }

        var pageIndex = request.PageIndex < 1 ? 1 : request.PageIndex;
        var pageSize = request.PageSize < 1 ? 10 : Math.Min(request.PageSize, 100);

        var paged = await employeeRepository.GetEmployeeCheckinsPagedAsync(
            request.EmployeeId,
            pageIndex,
            pageSize,
            request.FromDate,
            request.ToDate,
            request.Status,
            null,
            cancellationToken);

        return Result.Success(paged);
    }
}
