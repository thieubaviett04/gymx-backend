using GymX.Application.Common.Interfaces.Repositories;
using GymX.Application.Modules.Employees.DTOs.Response;
using GymX.Domain.Common.Models;
using GymX.Domain.Errors;
using MediatR;

namespace GymX.Application.Modules.Employees.Queries.GetEmployeeFaceDetail;

public class GetEmployeeFaceDetailQueryHandler(IEmployeeRepository employeeRepository)
    : IRequestHandler<GetEmployeeFaceDetailQuery, Result<EmployeeFaceDetailDto>>
{
    public async Task<Result<EmployeeFaceDetailDto>> Handle(
        GetEmployeeFaceDetailQuery request,
        CancellationToken cancellationToken)
    {
        var dto = await employeeRepository.GetEmployeeFaceDetailAsync(request.EmployeeId, cancellationToken);
        return dto is null
            ? Result.Failure<EmployeeFaceDetailDto>(EmployeeFaceErrors.EmployeeNotFound)
            : Result.Success(dto);
    }
}
