using GymX.Application.Modules.Packages.DTOs.Response;
using GymX.Domain.Common.Models;
using MediatR;

namespace GymX.Application.Modules.Packages.Queries.GetPackageActiveMembers;

public record GetPackageActiveMembersQuery(
    Guid PackageId,
    int PageIndex = 1,
    int PageSize = 10) : IRequest<Result<PagedResult<PackageActiveMemberDto>>>;
