using GymX.Application.Common.Interfaces.Repositories;
using GymX.Application.Modules.POS.DTOs;
using GymX.Domain.Common.Models;
using MediatR;

namespace GymX.Application.Modules.POS.Queries.GetDayTickets;

public class GetDayTicketsQueryHandler(IDayTicketRepository dayTicketRepository)
    : IRequestHandler<GetDayTicketsQuery, Result<List<DayTicketDto>>>
{
    public async Task<Result<List<DayTicketDto>>> Handle(
        GetDayTicketsQuery request,
        CancellationToken cancellationToken)
    {
        var targetDate = request.Date ?? DateOnly.FromDateTime(DateTime.UtcNow.AddHours(7));
        var tickets = await dayTicketRepository.GetTodayTicketsAsync(
            targetDate,
            request.Search,
            request.Status,
            cancellationToken);

        return Result.Success(tickets);
    }
}
