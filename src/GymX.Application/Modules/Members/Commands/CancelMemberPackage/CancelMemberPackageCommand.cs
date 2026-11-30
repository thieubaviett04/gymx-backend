using GymX.Domain.Common.Models;
using MediatR;

namespace GymX.Application.Modules.Members.Commands.CancelMemberPackage;

public record CancelMemberPackageCommand(Guid MemberId, Guid PackageId, string? Reason = null) : IRequest<Result<bool>>;
