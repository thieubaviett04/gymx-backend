using GymX.Application.Common.Interfaces.ElectronicContracts;
using GymX.Application.Modules.ElectronicContracts.DTOs.Response;
using GymX.Domain.Common.Models;
using MediatR;

namespace GymX.Application.Modules.ElectronicContracts.Commands.VerifyElectronicContractPdf;

public sealed class VerifyElectronicContractPdfCommandHandler(
    IElectronicContractWorkflowService workflowService)
    : IRequestHandler<VerifyElectronicContractPdfCommand, Result<ContractVerificationResultDto>>
{
    public Task<Result<ContractVerificationResultDto>> Handle(
        VerifyElectronicContractPdfCommand request,
        CancellationToken cancellationToken) =>
        workflowService.VerifyUploadedPdfAsync(request.PdfBytes, cancellationToken);
}
