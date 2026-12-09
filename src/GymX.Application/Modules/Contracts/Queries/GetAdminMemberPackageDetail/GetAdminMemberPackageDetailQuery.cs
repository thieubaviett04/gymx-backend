using GymX.Application.Modules.Contracts.DTOs.Response;
using GymX.Domain.Common.Models;
using MediatR;

namespace GymX.Application.Modules.Contracts.Queries.GetAdminMemberPackageDetail;

public sealed record GetAdminMemberPackageDetailQuery(Guid Id) : IRequest<Result<AdminMemberPackageDetailDto>>;
