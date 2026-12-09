using GymX.Application.Common.Interfaces.Repositories;
using GymX.Application.Modules.Employees.DTOs.Response;
using GymX.Domain.Common.Models;
using MediatR;

namespace GymX.Application.Modules.Employees.Queries.GetEmployeeLookup;

public class GetEmployeeLookupQueryHandler(IEmployeeRepository employeeRepository)
    : IRequestHandler<GetEmployeeLookupQuery, Result<List<EmployeeLookupDto>>>
{
    public async Task<Result<List<EmployeeLookupDto>>> Handle(
        GetEmployeeLookupQuery request,
        CancellationToken cancellationToken)
    {
        var items = await employeeRepository.GetActiveLookupAsync(request.Positions, cancellationToken);
        return Result.Success(items);
    }
}
