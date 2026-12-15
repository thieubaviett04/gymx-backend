using GymX.Application.Common.Interfaces.Repositories;
using GymX.Application.Modules.ElectronicContracts.Commands.SendSigningLink;
using GymX.Application.Modules.ElectronicContracts.DTOs.Response;
using GymX.Domain.Common.Models;
using GymX.Domain.Constants.Contracts;
using GymX.Domain.Errors;
using MediatR;

namespace GymX.Application.Modules.ElectronicContracts.Commands.RefreshPendingElectronicContract;

public sealed class RefreshPendingElectronicContractCommandHandler(
    IElectronicContractRepository electronicContractRepository,
    ISender sender)
    : IRequestHandler<RefreshPendingElectronicContractCommand, Result<ElectronicContractSummaryDto>>
{
    public async Task<Result<ElectronicContractSummaryDto>> Handle(
        RefreshPendingElectronicContractCommand request,
        CancellationToken cancellationToken)
    {
        var normalizedType = ElectronicContractDocumentType.NormalizeSignableType(request.DocumentType);
        if (normalizedType is null)
            return Result.Failure<ElectronicContractSummaryDto>(ElectronicContractErrors.InvalidDocumentType);

        var existingContract = await electronicContractRepository.GetByReferenceAsync(
            normalizedType,
            request.ReferenceId,
            cancellationToken);
        if (existingContract is null || existingContract.HasAnyPartySigned() || existingContract.IsCancelled())
            return Result.Failure<ElectronicContractSummaryDto>(ElectronicContractErrors.NotFound);

        return await sender.Send(
            new SendSigningLinkCommand(request.ReferenceId, normalizedType, null, EnforceCooldown: false),
            cancellationToken);
    }
}
