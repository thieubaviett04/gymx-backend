using GymX.Application.Common.Interfaces.Repositories;
using GymX.Application.Modules.Employees.DTOs.Response;
using GymX.Domain.Common.Models;
using GymX.Domain.Errors;
using MediatR;

namespace GymX.Application.Modules.Employees.Queries.GetEmployeeFaceByCode;

public class GetEmployeeFaceByCodeQueryHandler(IEmployeeRepository employeeRepository)
    : IRequestHandler<GetEmployeeFaceByCodeQuery, Result<EmployeeFaceDetailDto>>
{
    public async Task<Result<EmployeeFaceDetailDto>> Handle(
        GetEmployeeFaceByCodeQuery request,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.EmployeeCode))
        {
            return Result.Failure<EmployeeFaceDetailDto>(EmployeeFaceErrors.EmployeeNotFound);
        }

        var dto = await employeeRepository.GetEmployeeFaceDetailByCodeAsync(request.EmployeeCode, cancellationToken);
        return dto is null
            ? Result.Failure<EmployeeFaceDetailDto>(EmployeeFaceErrors.EmployeeNotFound)
            : Result.Success(dto);
    }
}

