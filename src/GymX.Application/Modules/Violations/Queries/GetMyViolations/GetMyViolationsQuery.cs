using GymX.Application.Modules.Violations.DTOs.Response;
using GymX.Domain.Common.Models;
using MediatR;

namespace GymX.Application.Modules.Violations.Queries.GetMyViolations;

public record GetMyViolationsQuery(
    string? Search,
    string? Status,
    DateTime? FromDate,
    DateTime? ToDate,
    string? SortBy,
    int PageIndex = 1,
    int PageSize = 10) : IRequest<Result<PagedResult<ViolationSummaryDto>>>;
