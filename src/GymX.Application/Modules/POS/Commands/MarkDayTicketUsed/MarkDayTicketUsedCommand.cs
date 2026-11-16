using GymX.Application.Modules.POS.DTOs;
using GymX.Domain.Common.Models;
using MediatR;

namespace GymX.Application.Modules.POS.Commands.MarkDayTicketUsed;

public record MarkDayTicketUsedCommand(Guid Id) : IRequest<Result<DayTicketDto>>;
