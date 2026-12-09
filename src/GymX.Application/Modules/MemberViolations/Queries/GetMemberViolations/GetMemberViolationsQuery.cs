using GymX.Application.Modules.MemberViolations.DTOs.Response;
using GymX.Domain.Common.Models;
using MediatR;

namespace GymX.Application.Modules.MemberViolations.Queries.GetMemberViolations;

public sealed record GetMemberViolationsQuery(
    string? Search,
    Guid? MemberId,
    string? Status,
    DateTime? FromDate,
    DateTime? ToDate,
    int PageIndex = 1,
    int PageSize = 10) : IRequest<Result<PagedResult<MemberViolationSummaryDto>>>;
