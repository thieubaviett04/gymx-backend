using GymX.Application.Common.Interfaces.Repositories;
using GymX.Application.Modules.ContractRenewals.DTOs.Response;
using GymX.Domain.Common.Models;
using MediatR;

namespace GymX.Application.Modules.ContractRenewals.Queries.GetRenewalTickets;

public sealed class GetRenewalTicketsQueryHandler(IContractRenewalRepository repository)
    : IRequestHandler<GetRenewalTicketsQuery, Result<PagedResult<RenewalTicketSummaryDto>>>
{
    public async Task<Result<PagedResult<RenewalTicketSummaryDto>>> Handle(
        GetRenewalTicketsQuery request,
        CancellationToken cancellationToken)
    {
        var result = await repository.GetRenewalTicketsPagedAsync(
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
