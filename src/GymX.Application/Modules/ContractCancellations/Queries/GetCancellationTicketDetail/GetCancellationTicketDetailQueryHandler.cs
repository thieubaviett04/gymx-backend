using GymX.Application.Common.Interfaces.Repositories;
using GymX.Application.Modules.ContractCancellations.DTOs.Response;
using GymX.Domain.Common.Models;
using GymX.Domain.Errors;
using MediatR;

namespace GymX.Application.Modules.ContractCancellations.Queries.GetCancellationTicketDetail;

public sealed class GetCancellationTicketDetailQueryHandler(IContractCancellationRepository repository)
    : IRequestHandler<GetCancellationTicketDetailQuery, Result<CancellationTicketDetailDto>>
{
    public async Task<Result<CancellationTicketDetailDto>> Handle(
        GetCancellationTicketDetailQuery request,
        CancellationToken cancellationToken)
    {
        var detail = await repository.GetCancellationTicketDetailAsync(request.TicketId, cancellationToken);
        return detail is not null
            ? Result.Success(detail)
            : Result.Failure<CancellationTicketDetailDto>(ContractTicketErrors.CancellationNotFound);
    }
}
