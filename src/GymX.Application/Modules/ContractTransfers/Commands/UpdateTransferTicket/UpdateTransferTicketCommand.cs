using GymX.Application.Modules.ContractTransfers.DTOs.Response;
using GymX.Domain.Common.Models;
using MediatR;

namespace GymX.Application.Modules.ContractTransfers.Commands.UpdateTransferTicket;

public sealed record UpdateTransferTicketCommand(
    Guid TicketId,
    string? FeePayer) : IRequest<Result<TransferTicketDetailDto>>;
