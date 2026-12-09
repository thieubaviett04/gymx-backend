using GymX.Application.Modules.ContractFreezes.DTOs.Response;
using GymX.Domain.Common.Models;
using MediatR;

namespace GymX.Application.Modules.ContractFreezes.Commands.UpdateFreezeTicket;

public sealed record UpdateFreezeTicketCommand(
    Guid TicketId,
    DateOnly FreezeStartDate,
    DateOnly ResumeDate,
    int FreezeMonths,
    int FreezeDays,
    string? Reason,
    string? Note) : IRequest<Result<FreezeTicketDetailDto>>;
