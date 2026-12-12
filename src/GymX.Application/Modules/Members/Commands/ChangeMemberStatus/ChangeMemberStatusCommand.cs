using GymX.Domain.Common.Models;
using MediatR;

namespace GymX.Application.Modules.Members.Commands.ChangeMemberStatus;

public sealed record ChangeMemberStatusCommand(
    Guid MemberId,
    string Status,
    DateOnly? EffectiveDate = null) : IRequest<Result<bool>>;
