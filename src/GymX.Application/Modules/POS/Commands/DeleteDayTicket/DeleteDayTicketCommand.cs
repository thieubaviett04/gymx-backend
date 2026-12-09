using GymX.Domain.Common.Models;
using MediatR;

namespace GymX.Application.Modules.POS.Commands.DeleteDayTicket;

public sealed record DeleteDayTicketCommand(Guid Id) : IRequest<Result<bool>>;
