using GymX.Application.Modules.Members.DTOs.Response;
using GymX.Domain.Common.Models;
using MediatR;

namespace GymX.Application.Modules.Members.Commands.ActivateMemberPackage;

public record ActivateMemberPackageCommand(Guid MemberId, Guid PackageId) : IRequest<Result<MemberPackageDetailDto>>;
