using GymX.Application.Modules.ContractRenewals.DTOs.Response;
using GymX.Domain.Common.Models;
using GymX.Domain.Entities.Members;

namespace GymX.Application.Common.Interfaces.Repositories;

public interface IContractRenewalRepository : IGenericRepository<MemberPackageRenewalHistory>
{
    Task<PagedResult<RenewalTicketSummaryDto>> GetRenewalTicketsPagedAsync(
        string? search,
        string? status,
        DateOnly? fromDate,
        DateOnly? toDate,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);
    Task<RenewalTicketDetailDto?> GetRenewalTicketDetailAsync(Guid ticketId, CancellationToken cancellationToken = default);
    Task<string> GenerateNextRenewalTicketCodeAsync(DateOnly date, CancellationToken cancellationToken = default);
    Task<List<MemberPackageRenewalHistory>> GetPendingByPackageIdAsync(Guid memberPackageId, CancellationToken cancellationToken = default);
    Task<List<MemberPackageRenewalHistory>> GetPendingByInvoiceIdAsync(Guid invoiceId, CancellationToken cancellationToken = default);
    Task<int> CountByPackageIdAsync(Guid memberPackageId, CancellationToken cancellationToken = default);
}
