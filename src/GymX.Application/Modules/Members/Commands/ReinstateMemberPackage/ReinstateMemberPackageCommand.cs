using GymX.Application.Modules.Members.DTOs.Response;
using GymX.Domain.Common.Models;
using MediatR;

namespace GymX.Application.Modules.Members.Commands.ReinstateMemberPackage;

public record ReinstateMemberPackageCommand(Guid MemberId, Guid PackageId, DateOnly? ResumeDate = null) : IRequest<Result<MemberPackageDetailDto>>;
