using GymX.Application.Common.Interfaces;
using GymX.Application.Common.Interfaces.Repositories;
using GymX.Application.Modules.Payroll.DTOs.Response;
using GymX.Domain.Common.Models;
using GymX.Domain.Constants;
using GymX.Domain.Errors;
using MediatR;

namespace GymX.Application.Modules.Payroll.Queries.GetMyPayslipById;

public sealed class GetMyPayslipByIdQueryHandler(
    ICurrentUserService currentUserService,
    IEmployeeRepository employeeRepository,
    IPayrollRepository payrollRepository) : IRequestHandler<GetMyPayslipByIdQuery, Result<PayslipDetailDto>>
{
    public async Task<Result<PayslipDetailDto>> Handle(GetMyPayslipByIdQuery request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrEmpty(currentUserService.UserId) || !Guid.TryParse(currentUserService.UserId, out var userId))
        {
            return Result.Failure<PayslipDetailDto>(
                Error.Unauthorized("Auth.Unauthorized", "Vui lòng đăng nhập để xem phiếu lương."));
        }

        var employee = await employeeRepository.GetByUserIdAsync(userId, cancellationToken);
        if (employee is null || employee.IsDeleted)
        {
            return Result.Failure<PayslipDetailDto>(
                Error.NotFound("Employee.NotFound", "Không tìm thấy hồ sơ nhân viên của bạn."));
        }

        var payslip = await payrollRepository.GetPayslipDetailByIdAsync(request.Id, cancellationToken);
        var isVisibleToStaff = payslip != null &&
                               (payslip.Status == PayslipStatus.Finalized || payslip.Status == PayslipStatus.Adjusting);
        if (payslip is null || payslip.EmployeeId != employee.Id || !isVisibleToStaff)
        {
            return Result.Failure<PayslipDetailDto>(PayrollErrors.PayslipNotFound(request.Id));
        }

        return Result.Success(payslip);
    }
}
