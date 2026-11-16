using GymX.Domain.Common.Models;
using MediatR;

namespace GymX.Application.Modules.Members.Commands.DeleteMember;

public record DeleteMemberCommand(Guid MemberId) : IRequest<Result>;
