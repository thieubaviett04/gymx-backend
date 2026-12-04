using GymX.Application.Modules.POS.DTOs;
using GymX.Domain.Common.Models;
using MediatR;

namespace GymX.Application.Modules.POS.Queries.GetDayTickets;

public record GetDayTicketsQuery(
    DateOnly? Date = null,
    DateOnly? FromDate = null,
    DateOnly? ToDate = null,
    string? Search = null,
    string? Status = null,
    string? CustomerType = null,
    int Page = 1,
    int PageSize = 20) : IRequest<Result<PagedResult<DayTicketDto>>>;
