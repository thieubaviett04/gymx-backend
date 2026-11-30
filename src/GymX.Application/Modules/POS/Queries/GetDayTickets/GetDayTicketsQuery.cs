using GymX.Application.Modules.POS.DTOs;
using GymX.Domain.Common.Models;
using MediatR;

namespace GymX.Application.Modules.POS.Queries.GetDayTickets;

public record GetDayTicketsQuery(
    DateOnly? Date = null,
    string? Search = null,
    string? Status = null) : IRequest<Result<List<DayTicketDto>>>;
