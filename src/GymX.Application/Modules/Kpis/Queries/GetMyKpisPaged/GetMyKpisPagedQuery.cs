using GymX.Application.Modules.Kpis.DTOs.Response;
using GymX.Domain.Common.Models;
using MediatR;

namespace GymX.Application.Modules.Kpis.Queries.GetMyKpisPaged;

public sealed record GetMyKpisPagedQuery(
    Guid UserId,
    int? Month,
    int? Year,
    string? Search,
    string? Status,
    int PageIndex = 1,
    int PageSize = 10,
    bool IncludeAllPeriods = false) : IRequest<Result<PagedResult<EmployeeKpiProgressSummaryDto>>>;
