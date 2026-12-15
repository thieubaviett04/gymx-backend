using GymX.Domain.Constants.Contracts;

namespace GymX.Infrastructure.Services.ElectronicContracts.Abstractions;

public interface IElectronicContractEmailComposer
{
    Task<bool> SendSigningInvitationAsync(
        string memberEmail,
        string memberFullName,
        string contractNumber,
        string packageName,
        decimal finalTotalAmount,
        string signingUrl,
        DateTime expiresAtUtc,
        CancellationToken cancellationToken = default,
        string documentType = ElectronicContractDocumentType.Registration,
        string? signerRoleLabel = null);

    Task<bool> SendOtpEmailAsync(
        string memberEmail,
        string memberFullName,
        string contractNumber,
        string otpCode,
        DateTime expiresAtUtc,
        CancellationToken cancellationToken = default,
        string documentType = ElectronicContractDocumentType.Registration);

    Task<bool> SendSignedContractPdfAsync(
        string memberEmail,
        string memberFullName,
        string contractNumber,
        string packageName,
        DateTime signedAtUtc,
        string documentHashSha256,
        string verifyUrl,
        byte[] signedPdfBytes,
        CancellationToken cancellationToken = default,
        string documentType = ElectronicContractDocumentType.Registration);
}
