using GymX.Application.Modules.Members.DTOs.Response;
using GymX.Domain.Common.Models;
using MediatR;

namespace GymX.Application.Modules.Members.Commands.ActivateMemberPackage;

public record ActivateMemberPackageCommand(Guid MemberId, Guid PackageId, DateOnly? ActivationDate = null) : IRequest<Result<MemberPackageDetailDto>>;
