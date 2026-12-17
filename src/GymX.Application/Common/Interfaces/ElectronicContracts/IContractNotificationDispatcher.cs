using GymX.Domain.Entities.Contracts;

namespace GymX.Application.Common.Interfaces.ElectronicContracts;

public interface IContractNotificationDispatcher
{
    Task DispatchSingleInvitationAndDisplayAsync(
        ElectronicContract contract,
        string memberEmail,
        string memberFullName,
        string memberCode,
        string packageName,
        decimal finalTotalAmount,
        string signingUrl,
        CancellationToken cancellationToken = default);

    Task DispatchTransferInvitationAndDisplayAsync(
        ElectronicContract contract,
        string sourceMemberEmail,
        string sourceMemberFullName,
        string sourceMemberCode,
        string targetMemberEmail,
        string targetMemberFullName,
        string targetMemberCode,
        string packageName,
        decimal finalTotalAmount,
        string? primarySigningUrl,
        string? secondarySigningUrl,
        bool sendPrimaryEmail,
        bool sendSecondaryEmail,
        CancellationToken cancellationToken = default);

    Task NotifyPartialSigningAsync(
        ElectronicContract contract,
        ElectronicContractSnapshot snapshot,
        string signerRole,
        string signerFullName,
        DateTime signedAtUtc,
        CancellationToken cancellationToken = default);

    Task NotifyFullSigningAndDispatchEmailsAsync(
        ElectronicContract contract,
        ElectronicContractSnapshot snapshot,
        string signerRole,
        DateTime signedAtUtc,
        string documentHashSha256,
        string verifyUrl,
        byte[] signedPdfBytes,
        CancellationToken cancellationToken = default);
}
