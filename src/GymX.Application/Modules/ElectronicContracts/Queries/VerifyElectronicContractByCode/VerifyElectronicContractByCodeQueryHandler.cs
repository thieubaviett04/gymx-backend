using GymX.Application.Common.Interfaces.ElectronicContracts;
using GymX.Application.Modules.ElectronicContracts.DTOs.Response;
using GymX.Domain.Common.Models;
using MediatR;

namespace GymX.Application.Modules.ElectronicContracts.Queries.VerifyElectronicContractByCode;

public sealed class VerifyElectronicContractByCodeQueryHandler(
    IElectronicContractWorkflowService workflowService)
    : IRequestHandler<VerifyElectronicContractByCodeQuery, Result<ContractVerificationResultDto>>
{
    public Task<Result<ContractVerificationResultDto>> Handle(
        VerifyElectronicContractByCodeQuery request,
        CancellationToken cancellationToken) =>
        workflowService.VerifyByContractNumberAsync(request.ContractNumber, cancellationToken);
}
