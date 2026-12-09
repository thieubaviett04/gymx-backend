using GymX.Application.Modules.ContractFreezes.DTOs.Response;
using GymX.Domain.Common.Models;
using MediatR;

namespace GymX.Application.Modules.ContractFreezes.Commands.CancelFreezeTicket;

public sealed record CancelFreezeTicketCommand(Guid TicketId, string? Reason = null)
    : IRequest<Result<FreezeTicketDetailDto>>;
