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
    DateTime ExpiresAtUtc);

public sealed record ContractSignedRealtimePayload(
    Guid MemberPackageId,
    Guid ElectronicContractId,
    string ContractNumber,
    string MemberFullName,
    DateTime SignedAtUtc,
    string DocumentHashSha256);

public interface IContractRealtimeNotifier
{
    Task NotifyContractSigningRequestedAsync(
        ContractSigningDisplayPayload payload,
        CancellationToken cancellationToken = default);

    Task NotifyContractSignedAsync(
        ContractSignedRealtimePayload payload,
        CancellationToken cancellationToken = default);
}
