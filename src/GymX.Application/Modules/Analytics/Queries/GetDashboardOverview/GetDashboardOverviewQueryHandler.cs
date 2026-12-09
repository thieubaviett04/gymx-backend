using GymX.Application.Common.Interfaces.Repositories;
using GymX.Application.Modules.Analytics.DTOs.Response;
using GymX.Domain.Common.Models;
using MediatR;

namespace GymX.Application.Modules.Analytics.Queries.GetDashboardOverview;

public sealed class GetDashboardOverviewQueryHandler(
    IFinancialAnalyticsRepository financialAnalyticsRepository)
    : IRequestHandler<GetDashboardOverviewQuery, Result<DashboardOverviewDto>>
{
    public async Task<Result<DashboardOverviewDto>> Handle(
        GetDashboardOverviewQuery request,
        CancellationToken cancellationToken)
    {
        var chartPeriod = string.IsNullOrWhiteSpace(request.ChartPeriod)
            ? "year"
            : request.ChartPeriod.Trim().ToLowerInvariant();

        var dto = await financialAnalyticsRepository.GetDashboardOverviewAsync(chartPeriod, cancellationToken);
        return Result.Success(dto);
    }
}
