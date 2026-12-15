using GymX.Application.Common.Exceptions;
using GymX.Application.Common.Interfaces;
using GymX.Application.Common.Interfaces.ElectronicContracts;
using GymX.Application.Common.Interfaces.Repositories;
using GymX.Application.Modules.ElectronicContracts.DTOs.Response;
using GymX.Domain.Common.Models;
using GymX.Domain.Constants.Contracts;
using GymX.Domain.Entities.Contracts;
using GymX.Domain.Errors;
using MediatR;

namespace GymX.Application.Modules.ElectronicContracts.Commands.SignElectronicContract;

public sealed class SignElectronicContractCommandHandler(
    IElectronicContractRepository electronicContractRepository,
    IElectronicContractTemplateBuilder templateBuilder,
    IElectronicContractTokenService tokenService,
    IPrivateContractStorage privateStorage,
    IContractPdfSealingService pdfSealingService,
    IContractOtpService otpService,
    IContractLockProvider lockProvider,
    IContractNotificationDispatcher notificationDispatcher,
    IUnitOfWork unitOfWork,
    IDateTimeProvider dateTimeProvider)
    : IRequestHandler<SignElectronicContractCommand, Result<SignElectronicContractResultDto>>
{
    public async Task<Result<SignElectronicContractResultDto>> Handle(
        SignElectronicContractCommand request,
        CancellationToken cancellationToken)
    {
        var tokenHash = tokenService.HashToken(request.SigningToken);
        var initialContract = await electronicContractRepository.GetBySigningTokenHashAsync(tokenHash, cancellationToken);
        if (initialContract is null)
            return Result.Failure<SignElectronicContractResultDto>(ElectronicContractErrors.InvalidSigningToken);

        var contractLock = lockProvider.GetLock(initialContract.Id);
        await contractLock.WaitAsync(cancellationToken);
        try
        {
            return await ExecuteLockedSignAsync(initialContract, tokenHash, request, cancellationToken);
        }
        finally
        {
            contractLock.Release();
        }
    }

    private async Task<Result<SignElectronicContractResultDto>> ExecuteLockedSignAsync(
        ElectronicContract contract,
        string tokenHash,
        SignElectronicContractCommand request,
        CancellationToken cancellationToken)
    {
        const int maxAttempts = 2;
        DateTime? verifiedOtpAtUtc = null;
        string? savedSignaturePath = null;
        byte[]? decodedSignatureBytes = null;

        for (var attempt = 1; attempt <= maxAttempts; attempt++)
        {
            await electronicContractRepository.ReloadAsync(contract, cancellationToken);

            var precheckResult = await ValidateSigningStateAsync(contract, tokenHash, request, cancellationToken);
            if (!precheckResult.IsSuccess)
                return Result.Failure<SignElectronicContractResultDto>(precheckResult.Error);

            var (signerRole, alreadySignedResult) = precheckResult.Value;
            if (alreadySignedResult is not null)
                return Result.Success(alreadySignedResult);

            if (decodedSignatureBytes is null && !ElectronicContract.TryDecodeSignaturePng(request.SignatureImageBase64, out decodedSignatureBytes))
                return Result.Failure<SignElectronicContractResultDto>(ElectronicContractErrors.InvalidSignatureImage);

            if (!verifiedOtpAtUtc.HasValue)
            {
                var otpResult = await otpService.VerifyOtpAsync(contract.Id, request.OtpCode, cancellationToken, signerRole);
                if (!otpResult.IsSuccess)
                    return Result.Failure<SignElectronicContractResultDto>(otpResult.Error);

                verifiedOtpAtUtc = otpResult.Value;
            }

            var snapshot = templateBuilder.DeserializeSnapshot(contract.ContractSnapshotJson);
            if (snapshot is null)
                return Result.Failure<SignElectronicContractResultDto>(ElectronicContractErrors.NotFound);

            var signedAtUtc = dateTimeProvider.UtcNow;
            savedSignaturePath ??= await privateStorage.SaveSignatureImageAsync(
                contract.ContractNumber,
                contract.Id,
                decodedSignatureBytes,
                cancellationToken,
                roleSuffix: contract.RequiresDualSignature() ? signerRole : null);

            contract.RecordSignatureForRole(
                signerRole, signedAtUtc, verifiedOtpAtUtc.Value, savedSignaturePath,
                request.SignerIpAddress, request.SignerUserAgent);

            try
            {
                return contract.IsAwaitingSecondPartySignature()
                    ? await CommitPartialSignAsync(contract, snapshot, signerRole, signedAtUtc, cancellationToken)
                    : await SealAndCommitFullSignAsync(
                        contract, snapshot, signerRole, decodedSignatureBytes, savedSignaturePath,
                        verifiedOtpAtUtc.Value, signedAtUtc, request, cancellationToken);
            }
            catch (ConcurrencyException) when (attempt < maxAttempts)
            {
            }
            catch (ConcurrencyException)
            {
                return Result.Failure<SignElectronicContractResultDto>(ElectronicContractErrors.ConcurrencyConflict);
            }
        }

        return Result.Failure<SignElectronicContractResultDto>(ElectronicContractErrors.ConcurrencyConflict);
    }

    private async Task<Result<(string SignerRole, SignElectronicContractResultDto? AlreadySignedResult)>> ValidateSigningStateAsync(
        ElectronicContract contract,
        string tokenHash,
        SignElectronicContractCommand request,
        CancellationToken cancellationToken)
    {
        var signerRole = contract.ResolveSignerRoleByTokenHash(tokenHash);
        if (signerRole is null)
            return Result.Failure<(string, SignElectronicContractResultDto?)>(ElectronicContractErrors.InvalidSigningToken);

        var verifyUrl = tokenService.BuildVerifyUrl(contract.ContractNumber);
        if (contract.IsSigned())
            return Result.Success<(string, SignElectronicContractResultDto?)>((signerRole, SignElectronicContractResultDto.FromEntity(contract, signerRole, verifyUrl, dateTimeProvider.UtcNow, emailDelivered: true)));

        if (contract.IsSignerAlreadySigned(signerRole))
            return Result.Success<(string, SignElectronicContractResultDto?)>((signerRole, SignElectronicContractResultDto.FromEntity(contract, signerRole, verifyUrl, dateTimeProvider.UtcNow, emailDelivered: false)));

        if (contract.IsCancelled())
            return Result.Failure<(string, SignElectronicContractResultDto?)>(ElectronicContractErrors.ContractCancelled);

        var nowUtc = dateTimeProvider.UtcNow;
        if (contract.IsTokenExpiredForRole(signerRole, nowUtc))
        {
            if (contract.AreAllPendingTokensExpired(nowUtc))
            {
                contract.MarkExpired();
                electronicContractRepository.Update(contract);
                await unitOfWork.SaveChangesAsync(cancellationToken);
            }

            return Result.Failure<(string, SignElectronicContractResultDto?)>(ElectronicContractErrors.SigningTokenExpired);
        }

        return !request.AcceptedTerms
            ? Result.Failure<(string, SignElectronicContractResultDto?)>(ElectronicContractErrors.TermsAgreementRequired)
            : Result.Success<(string, SignElectronicContractResultDto?)>((signerRole, null));
    }

    private async Task<Result<SignElectronicContractResultDto>> CommitPartialSignAsync(
        ElectronicContract contract,
        ElectronicContractSnapshot snapshot,
        string signerRole,
        DateTime signedAtUtc,
        CancellationToken cancellationToken)
    {
        electronicContractRepository.Update(contract);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        var partialSignerName = string.Equals(signerRole, ElectronicContractSignerRole.Secondary, StringComparison.OrdinalIgnoreCase)
            ? (snapshot.SecondaryMemberFullName ?? "Bên nhận chuyển nhượng")
            : snapshot.MemberFullName;
        await notificationDispatcher.NotifyPartialSigningAsync(
            contract, snapshot, signerRole, partialSignerName, signedAtUtc, cancellationToken);

        return Result.Success(SignElectronicContractResultDto.FromEntity(
            contract, signerRole, tokenService.BuildVerifyUrl(contract.ContractNumber), dateTimeProvider.UtcNow, emailDelivered: false));
    }

    private async Task<Result<SignElectronicContractResultDto>> SealAndCommitFullSignAsync(
        ElectronicContract contract,
        ElectronicContractSnapshot snapshot,
        string signerRole,
        byte[] currentSignatureBytes,
        string savedSignaturePath,
        DateTime verifiedOtpAtUtc,
        DateTime signedAtUtc,
        SignElectronicContractCommand request,
        CancellationToken cancellationToken)
    {
        var verifyUrl = tokenService.BuildVerifyUrl(contract.ContractNumber);
        var sealedResult = await pdfSealingService.SealAndStoreAsync(
            contract, snapshot, signerRole, currentSignatureBytes, verifiedOtpAtUtc, signedAtUtc,
            verifyUrl, request.SignerIpAddress, cancellationToken);
        if (!sealedResult.IsSuccess)
            return Result.Failure<SignElectronicContractResultDto>(sealedResult.Error);

        var sealedPdf = sealedResult.Value;
        contract.SealCompletedSignature(
            signedAtUtc, dateTimeProvider.ToVietnamDate(signedAtUtc), verifiedOtpAtUtc, savedSignaturePath,
            sealedPdf.PdfStoragePath, sealedPdf.DocumentHashSha256,
            sealedPdf.Metadata.CertificateSubject, sealedPdf.Metadata.CertificateIssuer,
            sealedPdf.Metadata.CertificateThumbprint, sealedPdf.Metadata.CertificateSerialNumber,
            sealedPdf.Metadata.SignatureAlgorithm, request.SignerIpAddress, request.SignerUserAgent);

        await unitOfWork.ExecuteInTransactionAsync(async () =>
        {
            electronicContractRepository.Update(contract);
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }, cancellationToken);

        await notificationDispatcher.NotifyFullSigningAndDispatchEmailsAsync(
            contract, snapshot, signerRole, signedAtUtc,
            sealedPdf.DocumentHashSha256, verifyUrl, sealedPdf.SignedPdfBytes, cancellationToken);

        return Result.Success(SignElectronicContractResultDto.FromEntity(
            contract, signerRole, verifyUrl, dateTimeProvider.UtcNow, emailDelivered: true));
    }
}
