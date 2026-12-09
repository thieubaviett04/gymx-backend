using GymX.Domain.Common.Models;
using MediatR;

namespace GymX.Application.Modules.ContractCancellations.Commands.CancelMemberPackage;

public sealed record CancelMemberPackageCommand(Guid MemberId, Guid PackageId, string? Reason = null)
    : IRequest<Result<bool>>;
