using GymX.Application.Modules.POS.DTOs;
using GymX.Domain.Entities.Members;

namespace GymX.Application.Common.Interfaces.Repositories;

public interface IDayTicketRepository : IGenericRepository<DayTicket>
{
    Task<List<DayTicketDto>> GetTodayTicketsAsync(DateOnly date, string? search, string? status, CancellationToken cancellationToken = default);
    Task<List<DayTicket>> GetByIdsAsync(IEnumerable<Guid> ticketIds, CancellationToken cancellationToken = default);
}
