using GymX.Application.Common.Interfaces.ElectronicContracts;
using GymX.Application.Modules.ElectronicContracts.DTOs.Response;
using GymX.Domain.Common.Models;
using MediatR;

namespace GymX.Application.Modules.ElectronicContracts.Commands.SendSigningLink;

public sealed class SendSigningLinkCommandHandler(
    IElectronicContractWorkflowService workflowService)
    : IRequestHandler<SendSigningLinkCommand, Result<ElectronicContractSummaryDto>>
{
    public Task<Result<ElectronicContractSummaryDto>> Handle(
        SendSigningLinkCommand request,
        CancellationToken cancellationToken) =>
        workflowService.ResendSigningLinkAsync(request.MemberPackageId, cancellationToken);
}
