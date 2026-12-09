using GymX.Domain.Common.Models;
using MediatR;

namespace GymX.Application.Modules.ContractFreezes.Commands.DeleteFreezeTicket;

public sealed record DeleteFreezeTicketCommand(Guid TicketId) : IRequest<Result<bool>>;
