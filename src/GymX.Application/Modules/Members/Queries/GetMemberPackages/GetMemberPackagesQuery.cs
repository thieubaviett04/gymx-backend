using GymX.Application.Modules.Members.DTOs.Response;
using GymX.Domain.Common.Models;
using MediatR;

namespace GymX.Application.Modules.Members.Queries.GetMemberPackages;

public record GetMemberPackagesQuery(Guid MemberId) : IRequest<Result<List<MemberPackageDetailDto>>>;
