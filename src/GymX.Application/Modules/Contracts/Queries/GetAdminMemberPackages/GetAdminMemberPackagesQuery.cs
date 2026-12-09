using GymX.Application.Modules.Contracts.DTOs.Response;
using GymX.Domain.Common.Models;
using MediatR;

namespace GymX.Application.Modules.Contracts.Queries.GetAdminMemberPackages;

public sealed record GetAdminMemberPackagesQuery(
    string? Search = null,
    string? Status = null,
    int? ExpiringInDays = null,
    int Page = 1,
    int PageSize = 20) : IRequest<Result<PagedResult<AdminMemberPackageSummaryDto>>>;
