using GymX.Application.Modules.POS.DTOs;
using GymX.Domain.Common.Models;
using GymX.Domain.Entities.Members;

namespace GymX.Application.Common.Interfaces.Repositories;

public interface IDayTicketRepository : IGenericRepository<DayTicket>
{
    Task<PagedResult<DayTicketDto>> GetTicketsPagedAsync(
        DateOnly? date,
        DateOnly? fromDate,
        DateOnly? toDate,
        string? search,
        string? status,
        string? customerType,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);

    Task<DayTicketDto?> GetTicketDetailByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<List<DayTicketDto>> GetTicketDetailsByIdsAsync(IEnumerable<Guid> ids, CancellationToken cancellationToken = default);
    Task<List<DayTicket>> GetByIdsAsync(IEnumerable<Guid> ticketIds, CancellationToken cancellationToken = default);
    Task<List<DayTicket>> GetByInvoiceIdAsync(Guid invoiceId, CancellationToken cancellationToken = default);
    Task<string> GenerateNextTicketCodeAsync(DateOnly date, CancellationToken cancellationToken = default);
}
