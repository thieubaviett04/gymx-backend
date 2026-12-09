using GymX.Application.Modules.Contracts.DTOs.Response;
using GymX.Domain.Common.Models;
using MediatR;

namespace GymX.Application.Modules.Contracts.Queries.GetMemberPackages;

public sealed record GetMemberPackagesQuery(Guid MemberId) : IRequest<Result<List<MemberPackageDetailDto>>>;
