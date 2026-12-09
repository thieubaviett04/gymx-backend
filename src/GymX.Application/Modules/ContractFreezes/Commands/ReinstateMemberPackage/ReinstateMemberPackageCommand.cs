using GymX.Application.Modules.Contracts.DTOs.Response;
using GymX.Domain.Common.Models;
using MediatR;

namespace GymX.Application.Modules.ContractFreezes.Commands.ReinstateMemberPackage;

public sealed record ReinstateMemberPackageCommand(Guid MemberId, Guid PackageId, DateOnly? ResumeDate = null)
    : IRequest<Result<MemberPackageDetailDto>>;
