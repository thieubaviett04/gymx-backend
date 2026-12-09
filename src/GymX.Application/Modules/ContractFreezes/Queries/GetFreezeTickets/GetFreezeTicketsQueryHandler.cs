using GymX.Application.Common.Interfaces.Repositories;
using GymX.Application.Modules.ContractFreezes.DTOs.Response;
using GymX.Domain.Common.Models;
using MediatR;

namespace GymX.Application.Modules.ContractFreezes.Queries.GetFreezeTickets;

public sealed class GetFreezeTicketsQueryHandler(IContractFreezeRepository repository)
    : IRequestHandler<GetFreezeTicketsQuery, Result<PagedResult<FreezeTicketSummaryDto>>>
{
    public async Task<Result<PagedResult<FreezeTicketSummaryDto>>> Handle(
        GetFreezeTicketsQuery request,
        CancellationToken cancellationToken)
    {
        var result = await repository.GetFreezeTicketsPagedAsync(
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
