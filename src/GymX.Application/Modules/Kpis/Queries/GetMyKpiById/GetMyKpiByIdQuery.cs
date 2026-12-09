using GymX.Application.Modules.Kpis.DTOs.Response;
using GymX.Domain.Common.Models;
using MediatR;

namespace GymX.Application.Modules.Kpis.Queries.GetMyKpiById;

public sealed record GetMyKpiByIdQuery(Guid UserId, Guid KpiId) : IRequest<Result<EmployeeKpiDetailDto>>;
