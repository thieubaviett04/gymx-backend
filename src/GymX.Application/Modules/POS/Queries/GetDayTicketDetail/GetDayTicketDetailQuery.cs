using GymX.Application.Modules.POS.DTOs;
using GymX.Domain.Common.Models;
using MediatR;

namespace GymX.Application.Modules.POS.Queries.GetDayTicketDetail;

public sealed record GetDayTicketDetailQuery(Guid Id) : IRequest<Result<DayTicketDto>>;
