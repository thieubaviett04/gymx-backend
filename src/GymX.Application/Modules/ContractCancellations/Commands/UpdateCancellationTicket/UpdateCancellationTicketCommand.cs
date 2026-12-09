using GymX.Application.Modules.ContractCancellations.DTOs.Response;
using GymX.Domain.Common.Models;
using MediatR;

namespace GymX.Application.Modules.ContractCancellations.Commands.UpdateCancellationTicket;

public sealed record UpdateCancellationTicketCommand(
    Guid TicketId,
    decimal CancelFee,
    decimal RefundAmount,
    DateOnly? RefundDate,
    string? Reason,
    string? Note) : IRequest<Result<CancellationTicketDetailDto>>;
