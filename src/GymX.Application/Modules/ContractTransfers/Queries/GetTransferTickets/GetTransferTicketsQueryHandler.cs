using GymX.Application.Common.Interfaces.Repositories;
using GymX.Application.Modules.ContractTransfers.DTOs.Response;
using GymX.Domain.Common.Models;
using MediatR;

namespace GymX.Application.Modules.ContractTransfers.Queries.GetTransferTickets;

public sealed class GetTransferTicketsQueryHandler(IContractTransferRepository repository)
    : IRequestHandler<GetTransferTicketsQuery, Result<PagedResult<TransferTicketSummaryDto>>>
{
    public async Task<Result<PagedResult<TransferTicketSummaryDto>>> Handle(
        GetTransferTicketsQuery request,
        CancellationToken cancellationToken)
    {
        var result = await repository.GetTransferTicketsPagedAsync(
            request.Search,
            request.Status,
            request.FromDate,
            request.ToDate,
            request.Page,
            request.PageSize,
            request.MemberPackageId,
            cancellationToken);

        return Result.Success(result);
    }
}
