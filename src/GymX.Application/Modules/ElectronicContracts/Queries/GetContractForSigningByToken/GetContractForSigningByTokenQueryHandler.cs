using GymX.Application.Common.Interfaces;
using GymX.Application.Common.Interfaces.ElectronicContracts;
using GymX.Application.Common.Interfaces.Repositories;
using GymX.Application.Modules.ElectronicContracts.DTOs.Response;
using GymX.Domain.Common.Models;
using GymX.Domain.Constants.Contracts;
using GymX.Domain.Errors;
using MediatR;

namespace GymX.Application.Modules.ElectronicContracts.Queries.GetContractForSigningByToken;

public sealed class GetContractForSigningByTokenQueryHandler(
    IElectronicContractRepository electronicContractRepository,
    IElectronicContractTokenService tokenService,
    IElectronicContractTemplateBuilder templateBuilder,
    IUnitOfWork unitOfWork,
    IDateTimeProvider dateTimeProvider)
    : IRequestHandler<GetContractForSigningByTokenQuery, Result<PublicContractSigningDto>>
{
    public async Task<Result<PublicContractSigningDto>> Handle(
        GetContractForSigningByTokenQuery request,
        CancellationToken cancellationToken)
    {
        var tokenHash = tokenService.HashToken(request.SigningToken);
        var contract = await electronicContractRepository.GetBySigningTokenHashAsync(tokenHash, cancellationToken);
        var signerRole = contract?.ResolveSignerRoleByTokenHash(tokenHash);
        if (contract is null || signerRole is null)
            return Result.Failure<PublicContractSigningDto>(ElectronicContractErrors.InvalidSigningToken);

        if (contract.IsCancelled())
            return Result.Failure<PublicContractSigningDto>(ElectronicContractErrors.ContractCancelled);

        var nowUtc = dateTimeProvider.UtcNow;
        var currentPartySigned = contract.IsSignerAlreadySigned(signerRole);
        var isExpired = !contract.IsSigned() && !currentPartySigned && contract.IsTokenExpiredForRole(signerRole, nowUtc);
        if (isExpired && contract.Status == ElectronicContractStatus.PendingSignature && contract.AreAllPendingTokensExpired(nowUtc))
        {
            contract.MarkExpired();
            electronicContractRepository.Update(contract);
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }

        return Result.Success(new PublicContractSigningDto
        {
            ContractId = contract.Id,
            ContractNumber = contract.ContractNumber,
            DocumentType = contract.DocumentType,
            Status = contract.Status,
            SignerRole = signerRole,
            RequiresDualSignature = contract.RequiresDualSignature(),
            CurrentPartySigned = currentPartySigned,
            PrimarySignedAtUtc = contract.PrimarySignedAtUtc,
            SecondarySignedAtUtc = contract.SecondarySignedAtUtc,
            MaskedMemberEmail = contract.GetMaskedSignerEmail(signerRole),
            SigningTokenExpiresAtUtc = contract.GetSigningTokenExpiresAtUtc(signerRole),
            IsExpired = isExpired,
            IsSigned = contract.IsSigned(),
            SignedAtUtc = contract.SignedAtUtc,
            DocumentHashSha256 = contract.DocumentHashSha256,
            CertificateSubject = contract.CertificateSubject,
            CertificateSerialNumber = contract.CertificateSerialNumber,
            VerifyUrl = tokenService.BuildVerifyUrl(contract.ContractNumber),
            Snapshot = templateBuilder.DeserializeSnapshot(contract.ContractSnapshotJson)
        });
    }
}
