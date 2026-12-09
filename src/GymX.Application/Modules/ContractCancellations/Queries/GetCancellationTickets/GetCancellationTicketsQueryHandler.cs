using GymX.Application.Common.Interfaces.Repositories;
using GymX.Application.Modules.ContractCancellations.DTOs.Response;
using GymX.Domain.Common.Models;
using MediatR;

namespace GymX.Application.Modules.ContractCancellations.Queries.GetCancellationTickets;

public sealed class GetCancellationTicketsQueryHandler(IContractCancellationRepository repository)
    : IRequestHandler<GetCancellationTicketsQuery, Result<PagedResult<CancellationTicketSummaryDto>>>
{
    public async Task<Result<PagedResult<CancellationTicketSummaryDto>>> Handle(
        GetCancellationTicketsQuery request,
        CancellationToken cancellationToken)
    {
        var result = await repository.GetCancellationTicketsPagedAsync(
            request.Search,
            request.Status,
            request.FromDate,
            request.ToDate,
            request.Page,
            request.PageSize,
            cancellationToken);

        return Result.Success(result);
    }
}
