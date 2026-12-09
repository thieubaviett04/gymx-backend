using GymX.Application.Modules.Analytics.DTOs.Response;
using GymX.Domain.Common.Models;
using MediatR;

namespace GymX.Application.Modules.Analytics.Queries.GetDashboardOverview;

public sealed record GetDashboardOverviewQuery(
    string ChartPeriod = "year") : IRequest<Result<DashboardOverviewDto>>;
