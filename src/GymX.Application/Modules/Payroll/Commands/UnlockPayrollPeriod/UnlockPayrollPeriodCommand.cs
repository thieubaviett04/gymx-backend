using GymX.Application.Modules.Payroll.DTOs.Response;
using GymX.Domain.Common.Models;
using MediatR;

namespace GymX.Application.Modules.Payroll.Commands.UnlockPayrollPeriod;

public sealed record UnlockPayrollPeriodCommand(Guid PeriodId) : IRequest<Result<PayrollPeriodDetailDto>>;
