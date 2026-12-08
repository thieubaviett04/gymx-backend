using GymX.Application.Common.Interfaces.Repositories;
using GymX.Application.Modules.Employees.DTOs.Response;
using GymX.Domain.Common.Models;
using MediatR;

namespace GymX.Application.Modules.Employees.Queries.GetEmployeeCheckinById;

public class GetEmployeeCheckinByIdQueryHandler(
    IEmployeeRepository employeeRepository)
    : IRequestHandler<GetEmployeeCheckinByIdQuery, Result<EmployeeCheckinItemDto>>
{
    public async Task<Result<EmployeeCheckinItemDto>> Handle(
        GetEmployeeCheckinByIdQuery request,
        CancellationToken cancellationToken)
    {
        var item = await employeeRepository.GetEmployeeCheckinByIdAsync(request.AttendanceId, cancellationToken);
        if (item is null)
        {
            return Result.Failure<EmployeeCheckinItemDto>(
                Error.NotFound("Attendance.NotFound", "Không tìm thấy phiên chấm công."));
        }

        return Result.Success(item);
    }
}
