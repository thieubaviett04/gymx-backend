using GymX.Application.Modules.ContractRenewals.DTOs.Response;
using GymX.Domain.Common.Models;
using MediatR;

namespace GymX.Application.Modules.ContractRenewals.Commands.CancelRenewalTicket;

public sealed record CancelRenewalTicketCommand(Guid TicketId, string? Reason = null)
    : IRequest<Result<RenewalTicketDetailDto>>;
