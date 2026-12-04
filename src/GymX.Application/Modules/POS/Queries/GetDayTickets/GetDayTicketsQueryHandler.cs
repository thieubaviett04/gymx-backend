using GymX.Application.Common.Interfaces.Repositories;
using GymX.Application.Modules.POS.DTOs;
using GymX.Domain.Common.Models;
using MediatR;

namespace GymX.Application.Modules.POS.Queries.GetDayTickets;

public class GetDayTicketsQueryHandler(IDayTicketRepository dayTicketRepository)
    : IRequestHandler<GetDayTicketsQuery, Result<PagedResult<DayTicketDto>>>
{
    public async Task<Result<PagedResult<DayTicketDto>>> Handle(
        GetDayTicketsQuery request,
        CancellationToken cancellationToken)
    {
        var result = await dayTicketRepository.GetTicketsPagedAsync(
            request.Date,
            request.FromDate,
            request.ToDate,
            request.Search,
            request.Status,
            request.CustomerType,
            request.Page,
            request.PageSize,
            cancellationToken);

        return Result.Success(result);
    }
}
