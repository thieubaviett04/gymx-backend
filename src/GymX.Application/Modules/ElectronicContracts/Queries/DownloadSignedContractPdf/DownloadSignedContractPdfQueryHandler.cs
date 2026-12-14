using GymX.Application.Common.Interfaces.ElectronicContracts;
using GymX.Application.Modules.ElectronicContracts.DTOs.Response;
using GymX.Domain.Common.Models;
using GymX.Domain.Errors;
using MediatR;

namespace GymX.Application.Modules.ElectronicContracts.Queries.DownloadSignedContractPdf;

public sealed class DownloadSignedContractPdfQueryHandler(
    IElectronicContractWorkflowService workflowService)
    : IRequestHandler<DownloadSignedContractPdfQuery, Result<ContractPdfFileDto>>
{
    public Task<Result<ContractPdfFileDto>> Handle(
        DownloadSignedContractPdfQuery request,
        CancellationToken cancellationToken)
    {
        if (request.ContractId.HasValue && request.ContractId.Value != Guid.Empty)
        {
            return workflowService.DownloadSignedPdfByIdAsync(request.ContractId.Value, cancellationToken);
        }

        if (!string.IsNullOrWhiteSpace(request.SigningToken))
        {
            return workflowService.DownloadSignedPdfByTokenAsync(request.SigningToken, cancellationToken);
        }

        return Task.FromResult(Result.Failure<ContractPdfFileDto>(ElectronicContractErrors.NotFound));
    }
}
