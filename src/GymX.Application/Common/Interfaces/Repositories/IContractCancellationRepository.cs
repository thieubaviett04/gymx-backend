using GymX.Application.Modules.ContractCancellations.DTOs.Response;
using GymX.Domain.Common.Models;
using GymX.Domain.Entities.Members;

namespace GymX.Application.Common.Interfaces.Repositories;

public interface IContractCancellationRepository : IGenericRepository<MemberPackageCancellationHistory>
{
    Task<PagedResult<CancellationTicketSummaryDto>> GetCancellationTicketsPagedAsync(
        string? search,
        string? status,
        DateOnly? fromDate,
        DateOnly? toDate,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);
    Task<CancellationTicketDetailDto?> GetCancellationTicketDetailAsync(Guid ticketId, CancellationToken cancellationToken = default);
    Task<string> GenerateNextCancellationTicketCodeAsync(DateOnly date, CancellationToken cancellationToken = default);
    Task<bool> HasPendingByPackageIdAsync(Guid memberPackageId, CancellationToken cancellationToken = default);
    Task<List<MemberPackageCancellationHistory>> GetPendingByInvoiceIdAsync(Guid invoiceId, CancellationToken cancellationToken = default);
}
