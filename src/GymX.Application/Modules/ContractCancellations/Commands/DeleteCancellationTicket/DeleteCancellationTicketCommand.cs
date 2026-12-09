using GymX.Domain.Common.Models;
using MediatR;

namespace GymX.Application.Modules.ContractCancellations.Commands.DeleteCancellationTicket;

public sealed record DeleteCancellationTicketCommand(Guid TicketId) : IRequest<Result<bool>>;
