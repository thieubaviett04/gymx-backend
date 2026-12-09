using GymX.Application.Common.Interfaces.Repositories;
using GymX.Application.Modules.ContractFreezes.DTOs.Response;
using GymX.Domain.Common.Models;
using GymX.Domain.Errors;
using MediatR;

namespace GymX.Application.Modules.ContractFreezes.Queries.GetFreezeTicketDetail;

public sealed class GetFreezeTicketDetailQueryHandler(IContractFreezeRepository repository)
    : IRequestHandler<GetFreezeTicketDetailQuery, Result<FreezeTicketDetailDto>>
{
    public async Task<Result<FreezeTicketDetailDto>> Handle(
        GetFreezeTicketDetailQuery request,
        CancellationToken cancellationToken)
    {
        var detail = await repository.GetFreezeTicketDetailAsync(request.TicketId, cancellationToken);
        return detail is not null
            ? Result.Success(detail)
            : Result.Failure<FreezeTicketDetailDto>(ContractTicketErrors.FreezeNotFound);
    }
}
