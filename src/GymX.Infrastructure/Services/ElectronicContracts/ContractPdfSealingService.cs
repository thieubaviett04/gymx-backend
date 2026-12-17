using GymX.Application.Common.Interfaces;
using GymX.Application.Common.Interfaces.ElectronicContracts;
using GymX.Domain.Common.Models;
using GymX.Domain.Constants.Contracts;
using GymX.Domain.Entities.Contracts;
using GymX.Domain.Errors;
using GymX.Infrastructure.Services.ElectronicContracts.Abstractions;

namespace GymX.Infrastructure.Services.ElectronicContracts;

public sealed class ContractPdfSealingService(
    IElectronicContractPdfGenerator pdfGenerator,
    IPdfDigitalSigner digitalSigner,
    IPrivateContractStorage privateStorage,
    IDateTimeProvider dateTimeProvider) : IContractPdfSealingService
{
    public async Task<Result<SealedContractPdfResult>> SealAndStoreAsync(
        ElectronicContract contract,
        ElectronicContractSnapshot snapshot,
        string signerRole,
        byte[] currentSignatureBytes,
        DateTime currentOtpAtUtc,
        DateTime signedAtUtc,
        string verifyUrl,
        string? signerIpAddress,
        CancellationToken cancellationToken = default)
    {
        var assetsResult = await ResolveSignatureAssetsAsync(contract, signerRole, currentSignatureBytes, currentOtpAtUtc, cancellationToken);
        if (!assetsResult.IsSuccess)
            return Result.Failure<SealedContractPdfResult>(assetsResult.Error);

        var (primaryBytes, primaryOtpVietnam, secondaryBytes, secondaryOtpVietnam) = assetsResult.Value;
        var activeCertificate = digitalSigner.GetActiveCertificateMetadata();
        var normalizedIp = string.IsNullOrWhiteSpace(signerIpAddress) ? "unknown" : signerIpAddress.Trim();

        var unsignedPdfBytes = pdfGenerator.GenerateContractPdf(new ElectronicContractPdfRenderRequest(
            Snapshot: snapshot,
            CustomerSignaturePngBytes: primaryBytes,
            SignedAtVn: dateTimeProvider.ToVietnamDateTime(signedAtUtc),
            OtpVerifiedAtVn: primaryOtpVietnam,
            SignerIpAddress: normalizedIp,
            VerifyUrl: verifyUrl,
            CertificateSubject: activeCertificate.CertificateSubject,
            CertificateSerialNumber: activeCertificate.CertificateSerialNumber,
            SecondaryCustomerSignaturePngBytes: secondaryBytes,
            SecondaryOtpVerifiedAtVn: secondaryOtpVietnam,
            PrimarySignedAtVn: contract.PrimarySignedAtUtc.HasValue ? dateTimeProvider.ToVietnamDateTime(contract.PrimarySignedAtUtc.Value) : null,
            SecondarySignedAtVn: contract.SecondarySignedAtUtc.HasValue ? dateTimeProvider.ToVietnamDateTime(contract.SecondarySignedAtUtc.Value) : null));

        var signedPdfResult = digitalSigner.SignPdf(
            unsignedPdfBytes, contract.ContractNumber, contract.GetDigitalSignatureReason(), snapshot.OrganizationAddress);
        var pdfStoragePath = await privateStorage.SaveContractPdfAsync(
            contract.ContractNumber, contract.Id, signedPdfResult.SignedPdfBytes, cancellationToken);

        return Result.Success(new SealedContractPdfResult(
            pdfStoragePath,
            signedPdfResult.SignedPdfBytes,
            signedPdfResult.DocumentHashSha256,
            signedPdfResult.Metadata));
    }

    private async Task<Result<(byte[] PrimaryBytes, DateTime PrimaryOtpVietnam, byte[]? SecondaryBytes, DateTime? SecondaryOtpVietnam)>> ResolveSignatureAssetsAsync(
        ElectronicContract contract,
        string signerRole,
        byte[] currentSignatureBytes,
        DateTime currentOtpAtUtc,
        CancellationToken cancellationToken)
    {
        if (!contract.RequiresDualSignature())
            return Result.Success<(byte[], DateTime, byte[]?, DateTime?)>((currentSignatureBytes, dateTimeProvider.ToVietnamDateTime(currentOtpAtUtc), null, null));

        var isPrimary = string.Equals(signerRole, ElectronicContractSignerRole.Primary, StringComparison.OrdinalIgnoreCase);
        var primaryBytes = isPrimary
            ? currentSignatureBytes
            : await privateStorage.ReadFileAsync(contract.CustomerSignatureStoragePath ?? string.Empty, cancellationToken) ?? [];
        var secondaryBytes = isPrimary
            ? await privateStorage.ReadFileAsync(contract.SecondarySignatureStoragePath ?? string.Empty, cancellationToken)
            : currentSignatureBytes;

        if (primaryBytes.Length == 0 || secondaryBytes is null || secondaryBytes.Length == 0)
            return Result.Failure<(byte[], DateTime, byte[]?, DateTime?)>(ElectronicContractErrors.InvalidSignatureImage);

        return Result.Success<(byte[], DateTime, byte[]?, DateTime?)>((
            primaryBytes,
            dateTimeProvider.ToVietnamDateTime(contract.OtpVerifiedAtUtc ?? currentOtpAtUtc),
            secondaryBytes,
            dateTimeProvider.ToVietnamDateTime(contract.SecondaryOtpVerifiedAtUtc ?? currentOtpAtUtc)));
    }
}
