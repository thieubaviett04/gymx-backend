using GymX.Application.Common.Interfaces;
using GymX.Application.Common.Interfaces.Repositories;
using GymX.Application.Modules.Violations.DTOs.Response;
using GymX.Domain.Common.Models;
using MediatR;

namespace GymX.Application.Modules.Violations.Queries.GetMyViolationById;

public class GetMyViolationByIdQueryHandler(
    ICurrentUserService currentUserService,
    IEmployeeRepository employeeRepository,
    IViolationRepository violationRepository)
    : IRequestHandler<GetMyViolationByIdQuery, Result<ViolationDetailDto>>
{
    public async Task<Result<ViolationDetailDto>> Handle(
        GetMyViolationByIdQuery request,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrEmpty(currentUserService.UserId) || !Guid.TryParse(currentUserService.UserId, out var userId))
        {
            return Result.Failure<ViolationDetailDto>(
                Error.Unauthorized("Auth.Unauthorized", "Vui lòng đăng nhập để xem chi tiết vi phạm."));
        }

        var employee = await employeeRepository.GetByUserIdAsync(userId, cancellationToken);
        if (employee is null || employee.IsDeleted)
        {
            return Result.Failure<ViolationDetailDto>(
                Error.NotFound("Employee.NotFound", "Không tìm thấy hồ sơ nhân viên của bạn."));
        }

        var detail = await violationRepository.GetViolationDetailByIdAsync(request.Id, cancellationToken);
        if (detail is null || detail.EmployeeId != employee.Id)
        {
            return Result.Failure<ViolationDetailDto>(
                Error.NotFound("Violation.NotFound", "Không tìm thấy biên bản vi phạm của bạn."));
        }

        return Result.Success(detail);
    }
}
