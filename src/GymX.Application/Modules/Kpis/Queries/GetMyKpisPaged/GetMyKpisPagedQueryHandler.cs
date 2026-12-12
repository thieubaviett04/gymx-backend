using GymX.Application.Common.Interfaces.Repositories;
using GymX.Application.Modules.Kpis.DTOs.Response;
using GymX.Domain.Common.Models;
using MediatR;

namespace GymX.Application.Modules.Kpis.Queries.GetMyKpisPaged;

public sealed class GetMyKpisPagedQueryHandler(
    IEmployeeKpiRepository employeeKpiRepository,
    IEmployeeRepository employeeRepository)
    : IRequestHandler<GetMyKpisPagedQuery, Result<PagedResult<EmployeeKpiProgressSummaryDto>>>
{
    public async Task<Result<PagedResult<EmployeeKpiProgressSummaryDto>>> Handle(
        GetMyKpisPagedQuery request,
        CancellationToken cancellationToken)
    {
        var employee = await employeeRepository.GetByUserIdAsync(request.UserId, cancellationToken);
        if (employee is null || employee.IsDeleted)
        {
            return Result.Failure<PagedResult<EmployeeKpiProgressSummaryDto>>(
                Error.NotFound("Employee.NotFound", "Không tìm thấy hồ sơ nhân viên của tài khoản này."));
        }

        var pageIndex = request.PageIndex < 1 ? 1 : request.PageIndex;
        var pageSize = request.PageSize < 1 ? 10 : Math.Min(request.PageSize, 100);
        var todayVn = DateTime.UtcNow.AddHours(7);
        int? filterMonth = request.IncludeAllPeriods ? null : (request.Month ?? todayVn.Month);
        int? filterYear = request.IncludeAllPeriods ? null : (request.Year ?? todayVn.Year);

        var paged = await employeeKpiRepository.GetMyKpisPagedAsync(
            employee.Id,
            filterMonth,
            filterYear,
            request.Search,
            request.Status,
            pageIndex,
            pageSize,
            cancellationToken);

        return Result.Success(paged);
    }
}
