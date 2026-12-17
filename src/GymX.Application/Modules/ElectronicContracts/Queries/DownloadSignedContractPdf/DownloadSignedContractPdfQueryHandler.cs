using GymX.Application.Common.Interfaces.ElectronicContracts;
using GymX.Application.Common.Interfaces.Repositories;
using GymX.Application.Modules.ElectronicContracts.DTOs.Response;
using GymX.Domain.Common.Models;
using GymX.Domain.Constants.Contracts;
using GymX.Domain.Entities.Contracts;
using GymX.Domain.Errors;
using MediatR;

namespace GymX.Application.Modules.ElectronicContracts.Queries.DownloadSignedContractPdf;

public sealed class DownloadSignedContractPdfQueryHandler(
    IElectronicContractRepository electronicContractRepository,
    IElectronicContractTokenService tokenService,
    IPrivateContractStorage privateStorage)
    : IRequestHandler<DownloadSignedContractPdfQuery, Result<ContractPdfFileDto>>
{
    public async Task<Result<ContractPdfFileDto>> Handle(
        DownloadSignedContractPdfQuery request,
        CancellationToken cancellationToken)
    {
        ElectronicContract? contract;
        if (request.ContractId.HasValue)
        {
            contract = await electronicContractRepository.GetByIdAsync(request.ContractId.Value, cancellationToken);
        }
        else if (!string.IsNullOrWhiteSpace(request.SigningToken))
        {
            var tokenHash = tokenService.HashToken(request.SigningToken);
            contract = await electronicContractRepository.GetBySigningTokenHashAsync(tokenHash, cancellationToken);
        }
        else
        {
            return Result.Failure<ContractPdfFileDto>(ElectronicContractErrors.NotFound);
        }

        if (contract is null)
            return Result.Failure<ContractPdfFileDto>(ElectronicContractErrors.NotFound);

        if (!contract.IsSigned() || string.IsNullOrWhiteSpace(contract.SignedPdfStoragePath))
            return Result.Failure<ContractPdfFileDto>(ElectronicContractErrors.SignedPdfNotAvailable);

        var pdfBytes = await privateStorage.ReadFileAsync(contract.SignedPdfStoragePath, cancellationToken);
        if (pdfBytes is null || pdfBytes.Length == 0)
            return Result.Failure<ContractPdfFileDto>(ElectronicContractErrors.SignedPdfNotAvailable);

        return Result.Success(new ContractPdfFileDto
        {
            FileBytes = pdfBytes,
            FileName = $"{ElectronicContractDocumentType.GetPdfFilePrefix(contract.DocumentType)}_{contract.ContractNumber}.pdf",
            ContentType = ElectronicContractDefaults.PdfContentType
        });
    }
}
