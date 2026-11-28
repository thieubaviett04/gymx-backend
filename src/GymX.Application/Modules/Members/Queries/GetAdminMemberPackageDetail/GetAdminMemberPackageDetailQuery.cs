using GymX.Application.Modules.Members.DTOs.Response;
using GymX.Domain.Common.Models;
using MediatR;

namespace GymX.Application.Modules.Members.Queries.GetAdminMemberPackageDetail;

public sealed record GetAdminMemberPackageDetailQuery(Guid Id) : IRequest<Result<AdminMemberPackageDetailDto>>;

