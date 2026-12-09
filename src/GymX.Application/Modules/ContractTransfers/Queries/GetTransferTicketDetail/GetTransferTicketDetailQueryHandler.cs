using GymX.Application.Common.Interfaces.Repositories;
using GymX.Application.Modules.ContractTransfers.DTOs.Response;
using GymX.Domain.Common.Models;
using GymX.Domain.Errors;
using MediatR;

namespace GymX.Application.Modules.ContractTransfers.Queries.GetTransferTicketDetail;

public sealed class GetTransferTicketDetailQueryHandler(IContractTransferRepository repository)
    : IRequestHandler<GetTransferTicketDetailQuery, Result<TransferTicketDetailDto>>
{
    public async Task<Result<TransferTicketDetailDto>> Handle(
        GetTransferTicketDetailQuery request,
        CancellationToken cancellationToken)
    {
        var detail = await repository.GetTransferTicketDetailAsync(request.TicketId, cancellationToken);
        return detail is not null
            ? Result.Success(detail)
            : Result.Failure<TransferTicketDetailDto>(ContractTicketErrors.TransferNotFound);
    }
}
