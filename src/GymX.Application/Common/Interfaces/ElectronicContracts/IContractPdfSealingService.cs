using GymX.Domain.Common.Models;
using GymX.Domain.Entities.Contracts;

namespace GymX.Application.Common.Interfaces.ElectronicContracts;

public sealed record SealedContractPdfResult(
    string PdfStoragePath,
    byte[] SignedPdfBytes,
    string DocumentHashSha256,
    DigitalSignatureMetadata Metadata);

public interface IContractPdfSealingService
{
    Task<Result<SealedContractPdfResult>> SealAndStoreAsync(
        ElectronicContract contract,
        ElectronicContractSnapshot snapshot,
        string signerRole,
        byte[] currentSignatureBytes,
        DateTime currentOtpAtUtc,
        DateTime signedAtUtc,
        string verifyUrl,
        string? signerIpAddress,
        CancellationToken cancellationToken = default);
}
