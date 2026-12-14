using GymX.Application.Common.Interfaces.ElectronicContracts;
using GymX.Application.Modules.ElectronicContracts.DTOs.Response;
using GymX.Domain.Common.Models;
using MediatR;

namespace GymX.Application.Modules.ElectronicContracts.Commands.SignElectronicContract;

public sealed class SignElectronicContractCommandHandler(
    IElectronicContractWorkflowService workflowService)
    : IRequestHandler<SignElectronicContractCommand, Result<SignElectronicContractResultDto>>
{
    public Task<Result<SignElectronicContractResultDto>> Handle(
        SignElectronicContractCommand request,
        CancellationToken cancellationToken) =>
        workflowService.SignContractAsync(
            request.SigningToken,
            request.OtpCode,
            request.SignatureImageBase64,
            request.AcceptedTerms,
            request.SignerIpAddress,
            request.SignerUserAgent,
            cancellationToken);
}
