using GymX.Application.Common.Interfaces;
using GymX.Application.Common.Interfaces.Repositories;
using GymX.Application.Modules.Violations.DTOs.Response;
using GymX.Domain.Common.Models;
using MediatR;

namespace GymX.Application.Modules.Violations.Queries.GetMyViolations;

public class GetMyViolationsQueryHandler(
    ICurrentUserService currentUserService,
    IEmployeeRepository employeeRepository,
    IViolationRepository violationRepository)
    : IRequestHandler<GetMyViolationsQuery, Result<PagedResult<ViolationSummaryDto>>>
{
    public async Task<Result<PagedResult<ViolationSummaryDto>>> Handle(
        GetMyViolationsQuery request,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrEmpty(currentUserService.UserId) || !Guid.TryParse(currentUserService.UserId, out var userId))
        {
            return Result.Failure<PagedResult<ViolationSummaryDto>>(
                Error.Unauthorized("Auth.Unauthorized", "Vui lòng đăng nhập để xem lịch sử vi phạm."));
        }

        var employee = await employeeRepository.GetByUserIdAsync(userId, cancellationToken);
        if (employee is null || employee.IsDeleted)
        {
            return Result.Failure<PagedResult<ViolationSummaryDto>>(
                Error.NotFound("Employee.NotFound", "Không tìm thấy hồ sơ nhân viên của bạn."));
        }

        var result = await violationRepository.GetViolationsPagedAsync(
            request.Search,
            employee.Id,
            penaltyRuleId: null,
            request.Status,
            request.FromDate,
            request.ToDate,
            request.SortBy,
            request.PageIndex,
            request.PageSize,
            cancellationToken);

        return Result.Success(result);
    }
}
