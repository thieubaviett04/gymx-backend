using GymX.Application.Modules.POS.DTOs;
using GymX.Domain.Common.Models;
using MediatR;

namespace GymX.Application.Modules.POS.Commands.CancelDayTicket;

public sealed record CancelDayTicketCommand(Guid Id, string? Reason = null) : IRequest<Result<DayTicketDto>>;
