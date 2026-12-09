using GymX.Application.Modules.ContractTransfers.DTOs.Response;
using GymX.Domain.Common.Models;
using MediatR;

namespace GymX.Application.Modules.ContractTransfers.Commands.CancelTransferTicket;

public sealed record CancelTransferTicketCommand(Guid TicketId, string? Reason = null)
    : IRequest<Result<TransferTicketDetailDto>>;
