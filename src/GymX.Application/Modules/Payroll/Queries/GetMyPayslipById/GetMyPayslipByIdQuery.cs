using GymX.Application.Modules.Payroll.DTOs.Response;
using GymX.Domain.Common.Models;
using MediatR;

namespace GymX.Application.Modules.Payroll.Queries.GetMyPayslipById;

public sealed record GetMyPayslipByIdQuery(Guid Id) : IRequest<Result<PayslipDetailDto>>;
