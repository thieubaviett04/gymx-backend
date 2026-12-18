using GymX.Application.Common.Interfaces.Repositories;
using GymX.Application.Modules.Payroll.DTOs.Response;
using GymX.Domain.Common.Models;
using GymX.Domain.Errors;
using MediatR;

namespace GymX.Application.Modules.Payroll.Queries.GetMonthlyAttendanceSummary;

public sealed class GetMonthlyAttendanceSummaryQueryHandler(
    IPayrollRepository payrollRepository)
    : IRequestHandler<GetMonthlyAttendanceSummaryQuery, Result<MonthlyAttendanceSummaryDto>>
{
    public async Task<Result<MonthlyAttendanceSummaryDto>> Handle(
        GetMonthlyAttendanceSummaryQuery request,
        CancellationToken cancellationToken)
    {
        if (request.Month is < 1 or > 12)
        {
            return Result.Failure<MonthlyAttendanceSummaryDto>(PayrollErrors.InvalidMonth);
        }

        if (request.Year is < 2000 or > 2100)
        {
            return Result.Failure<MonthlyAttendanceSummaryDto>(PayrollErrors.InvalidYear);
        }

        var summary = await payrollRepository.GetMonthlyAttendanceSummaryAsync(
            request.Month,
            request.Year,
            cancellationToken);

        return Result.Success(summary);
    }
}
