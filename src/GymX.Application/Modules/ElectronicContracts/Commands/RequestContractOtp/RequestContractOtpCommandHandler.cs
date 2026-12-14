using GymX.Application.Common.Interfaces.ElectronicContracts;
using GymX.Application.Modules.ElectronicContracts.DTOs.Response;
using GymX.Domain.Common.Models;
using MediatR;

namespace GymX.Application.Modules.ElectronicContracts.Commands.RequestContractOtp;

public sealed class RequestContractOtpCommandHandler(
    IElectronicContractWorkflowService workflowService)
    : IRequestHandler<RequestContractOtpCommand, Result<ContractOtpResponseDto>>
{
    public Task<Result<ContractOtpResponseDto>> Handle(
        RequestContractOtpCommand request,
        CancellationToken cancellationToken) =>
        workflowService.RequestOtpAsync(request.SigningToken, cancellationToken);
}
