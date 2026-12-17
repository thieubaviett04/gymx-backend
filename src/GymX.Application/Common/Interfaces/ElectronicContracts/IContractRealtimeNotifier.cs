using GymX.Domain.Constants.Contracts;

namespace GymX.Application.Common.Interfaces.ElectronicContracts;

public sealed record ContractSigningDisplayPayload(
    Guid MemberPackageId,
    Guid ElectronicContractId,
    string ContractNumber,
    string MemberFullName,
    string MemberCode,
    string PackageName,
    decimal FinalTotalAmount,
    string SigningUrl,
    DateTime ExpiresAtUtc,
    string DocumentType = ElectronicContractDocumentType.Registration,
    string? SecondaryMemberFullName = null,
    string? SecondaryMemberCode = null,
    string? SecondarySigningUrl = null,
    DateTime? PrimarySignedAtUtc = null,
    DateTime? SecondarySignedAtUtc = null);

public sealed record ContractSignedRealtimePayload(
    Guid MemberPackageId,
    Guid ElectronicContractId,
    string ContractNumber,
    string MemberFullName,
    DateTime SignedAtUtc,
    string DocumentHashSha256,
    string DocumentType = ElectronicContractDocumentType.Registration,
    string? Status = ElectronicContractStatus.Signed,
    string? SignedByRole = null,
    DateTime? PrimarySignedAtUtc = null,
    DateTime? SecondarySignedAtUtc = null);

public interface IContractRealtimeNotifier
{
    Task NotifyContractSigningRequestedAsync(
        ContractSigningDisplayPayload payload,
        CancellationToken cancellationToken = default);

    Task NotifyContractPartiallySignedAsync(
        ContractSignedRealtimePayload payload,
        CancellationToken cancellationToken = default);

    Task NotifyContractSignedAsync(
        ContractSignedRealtimePayload payload,
        CancellationToken cancellationToken = default);
}
