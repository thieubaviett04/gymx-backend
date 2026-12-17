using GymX.Application.Common.Interfaces;
using GymX.Application.Common.Interfaces.ElectronicContracts;
using GymX.Application.Common.Interfaces.Repositories;
using GymX.Application.Modules.ElectronicContracts.DTOs.Response;
using GymX.Domain.Common.Models;
using GymX.Domain.Constants.Contracts;
using GymX.Domain.Errors;
using MediatR;

namespace GymX.Application.Modules.ElectronicContracts.Queries.GetElectronicContractByReference;

public sealed class GetElectronicContractByReferenceQueryHandler(
    IElectronicContractRepository electronicContractRepository,
    IElectronicContractTokenService tokenService,
    IUnitOfWork unitOfWork,
    IDateTimeProvider dateTimeProvider)
    : IRequestHandler<GetElectronicContractByReferenceQuery, Result<ElectronicContractSummaryDto?>>
{
    public async Task<Result<ElectronicContractSummaryDto?>> Handle(
        GetElectronicContractByReferenceQuery request,
        CancellationToken cancellationToken)
    {
        var normalizedType = ElectronicContractDocumentType.NormalizeSignableType(request.DocumentType);
        if (normalizedType is null)
            return Result.Failure<ElectronicContractSummaryDto?>(ElectronicContractErrors.InvalidDocumentType);

        var contract = await electronicContractRepository.GetByReferenceAsync(normalizedType, request.ReferenceId, cancellationToken);
        if (contract is null)
            return Result.Success<ElectronicContractSummaryDto?>(null);

        if (!contract.IsSigned() && !contract.IsCancelled() && !contract.HasAnyPartySigned() &&
            contract.AreAllPendingTokensExpired(dateTimeProvider.UtcNow))
        {
            contract.MarkExpired();
            electronicContractRepository.Update(contract);
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }

        return Result.Success<ElectronicContractSummaryDto?>(
            ElectronicContractSummaryDto.FromEntity(
                contract,
                tokenService.BuildVerifyUrl(contract.ContractNumber)));
    }
}
