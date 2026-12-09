using GymX.Application.Common.Interfaces.Repositories;
using GymX.Application.Modules.ContractRenewals.DTOs.Response;
using GymX.Domain.Common.Models;
using GymX.Domain.Errors;
using MediatR;

namespace GymX.Application.Modules.ContractRenewals.Queries.GetRenewalTicketDetail;

public sealed class GetRenewalTicketDetailQueryHandler(IContractRenewalRepository repository)
    : IRequestHandler<GetRenewalTicketDetailQuery, Result<RenewalTicketDetailDto>>
{
    public async Task<Result<RenewalTicketDetailDto>> Handle(
        GetRenewalTicketDetailQuery request,
        CancellationToken cancellationToken)
    {
        var detail = await repository.GetRenewalTicketDetailAsync(request.TicketId, cancellationToken);
        return detail is not null
            ? Result.Success(detail)
            : Result.Failure<RenewalTicketDetailDto>(ContractTicketErrors.RenewalNotFound);
    }
}
