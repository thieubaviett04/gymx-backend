using GymX.Application.Modules.Payroll.DTOs.Response;
using GymX.Domain.Common.Models;
using MediatR;

namespace GymX.Application.Modules.Payroll.Queries.GetMonthlyAttendanceSummary;

public sealed record GetMonthlyAttendanceSummaryQuery(int Month, int Year) : IRequest<Result<MonthlyAttendanceSummaryDto>>;
