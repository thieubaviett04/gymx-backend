using GymX.Application.Modules.ContractRenewals.DTOs.Response;
using GymX.Domain.Common.Models;
using MediatR;

namespace GymX.Application.Modules.ContractRenewals.Commands.UpdateRenewalTicket;

public sealed record UpdateRenewalTicketCommand(
    Guid TicketId,
    int AddedMonths,
    int AddedDays,
    int AddedSessions,
    DateOnly ExtensionDate,
    DateOnly NewEndDate,
    string? Note) : IRequest<Result<RenewalTicketDetailDto>>;
