using GymX.Application.Modules.ContractCancellations.DTOs.Response;
using GymX.Domain.Common.Models;
using MediatR;

namespace GymX.Application.Modules.ContractCancellations.Commands.RevokeCancellationTicket;

public sealed record RevokeCancellationTicketCommand(Guid TicketId, string? Reason = null)
    : IRequest<Result<CancellationTicketDetailDto>>;
