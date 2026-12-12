using GymX.Application.Common.Interfaces.Repositories;
using GymX.Application.Modules.Kpis.DTOs.Response;
using GymX.Domain.Common.Models;
using GymX.Domain.Errors;
using MediatR;

namespace GymX.Application.Modules.Kpis.Queries.GetMyKpiById;

public sealed class GetMyKpiByIdQueryHandler(
    IEmployeeKpiRepository employeeKpiRepository,
    IEmployeeRepository employeeRepository)
    : IRequestHandler<GetMyKpiByIdQuery, Result<EmployeeKpiDetailDto>>
{
    public async Task<Result<EmployeeKpiDetailDto>> Handle(
        GetMyKpiByIdQuery request,
        CancellationToken cancellationToken)
    {
        var employee = await employeeRepository.GetByUserIdAsync(request.UserId, cancellationToken);
        if (employee is null || employee.IsDeleted)
        {
            return Result.Failure<EmployeeKpiDetailDto>(
                Error.NotFound("Employee.NotFound", "Không tìm thấy hồ sơ nhân viên của tài khoản này."));
        }

        var detail = await employeeKpiRepository.GetKpiDetailByIdAsync(request.KpiId, cancellationToken);
        if (detail is null || detail.EmployeeId != employee.Id)
        {
            return Result.Failure<EmployeeKpiDetailDto>(KpiErrors.EmployeeKpiNotFound);
        }

        return Result.Success(detail);
    }
}
