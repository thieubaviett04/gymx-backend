using GymX.Application.Modules.Contracts.DTOs.Response;
using GymX.Domain.Common.Models;
using MediatR;

namespace GymX.Application.Modules.Contracts.Commands.ActivateMemberPackage;

public sealed record ActivateMemberPackageCommand(Guid MemberId, Guid PackageId, DateOnly? ActivationDate = null)
    : IRequest<Result<MemberPackageDetailDto>>;
