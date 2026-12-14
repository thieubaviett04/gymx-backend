using GymX.Application.Common.Interfaces.ElectronicContracts;
using GymX.Application.Modules.ElectronicContracts.DTOs.Response;
using GymX.Domain.Common.Models;
using MediatR;

namespace GymX.Application.Modules.ElectronicContracts.Queries.GetContractForSigningByToken;

public sealed class GetContractForSigningByTokenQueryHandler(
    IElectronicContractWorkflowService workflowService)
    : IRequestHandler<GetContractForSigningByTokenQuery, Result<PublicContractSigningDto>>
{
    public Task<Result<PublicContractSigningDto>> Handle(
        GetContractForSigningByTokenQuery request,
        CancellationToken cancellationToken) =>
        workflowService.GetPublicSigningViewAsync(request.SigningToken, cancellationToken);
}
