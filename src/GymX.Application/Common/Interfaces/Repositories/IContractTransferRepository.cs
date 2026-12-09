using GymX.Application.Modules.ContractTransfers.DTOs.Response;
using GymX.Domain.Common.Models;
using GymX.Domain.Entities.Members;

namespace GymX.Application.Common.Interfaces.Repositories;

public interface IContractTransferRepository : IGenericRepository<MemberPackageTransferHistory>
{
    Task<PagedResult<TransferTicketSummaryDto>> GetTransferTicketsPagedAsync(
        string? search,
        string? status,
        DateOnly? fromDate,
        DateOnly? toDate,
        int page,
        int pageSize,
        Guid? memberPackageId = null,
        CancellationToken cancellationToken = default);
    Task<TransferTicketDetailDto?> GetTransferTicketDetailAsync(Guid ticketId, CancellationToken cancellationToken = default);
    Task<string> GenerateNextTransferTicketCodeAsync(DateOnly date, CancellationToken cancellationToken = default);
    Task<List<MemberPackageTransferHistory>> GetPendingBySourcePackageIdAsync(Guid sourceMemberPackageId, CancellationToken cancellationToken = default);
    Task<List<MemberPackageTransferHistory>> GetPendingByInvoiceIdAsync(Guid invoiceId, CancellationToken cancellationToken = default);
}
