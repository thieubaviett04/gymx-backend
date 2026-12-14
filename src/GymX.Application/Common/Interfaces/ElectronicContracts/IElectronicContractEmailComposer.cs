namespace GymX.Application.Common.Interfaces.ElectronicContracts;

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
        CancellationToken cancellationToken = default);

    Task<bool> SendOtpEmailAsync(
        string memberEmail,
        string memberFullName,
        string contractNumber,
        string otpCode,
        DateTime expiresAtUtc,
        CancellationToken cancellationToken = default);

    Task<bool> SendSignedContractPdfAsync(
        string memberEmail,
        string memberFullName,
        string contractNumber,
        string packageName,
        DateTime signedAtUtc,
        string documentHashSha256,
        string verifyUrl,
        byte[] signedPdfBytes,
        CancellationToken cancellationToken = default);
}
