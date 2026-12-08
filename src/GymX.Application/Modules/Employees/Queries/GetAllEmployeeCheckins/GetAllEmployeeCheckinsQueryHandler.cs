using GymX.Application.Common.Interfaces.Repositories;
using GymX.Application.Modules.Employees.DTOs.Response;
using GymX.Domain.Common.Models;
using MediatR;

namespace GymX.Application.Modules.Employees.Queries.GetAllEmployeeCheckins;

public class GetAllEmployeeCheckinsQueryHandler(
    IEmployeeRepository employeeRepository)
    : IRequestHandler<GetAllEmployeeCheckinsQuery, Result<PagedResult<EmployeeCheckinItemDto>>>
{
    public async Task<Result<PagedResult<EmployeeCheckinItemDto>>> Handle(
        GetAllEmployeeCheckinsQuery request,
        CancellationToken cancellationToken)
    {
        if (request.FromDate.HasValue && request.ToDate.HasValue && request.FromDate > request.ToDate)
        {
            return Result.Failure<PagedResult<EmployeeCheckinItemDto>>(
                Error.Validation("Attendance.InvalidDateRange", "Ngày bắt đầu không được lớn hơn ngày kết thúc."));
        }

        var pageIndex = request.PageIndex < 1 ? 1 : request.PageIndex;
        var pageSize = request.PageSize < 1 ? 10 : Math.Min(request.PageSize, 100);

        var paged = await employeeRepository.GetAllEmployeeCheckinsPagedAsync(
            request.Search,
            request.EmployeeId,
            request.Position,
            request.Status,
            request.FromDate,
            request.ToDate,
            pageIndex,
            pageSize,
            cancellationToken);

        return Result.Success(paged);
    }
}
