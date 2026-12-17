using GymX.Application.Common.Interfaces.ElectronicContracts;
using GymX.Domain.Common.Models;
using GymX.Domain.Entities.Members;

namespace GymX.Application.Common.Interfaces.Repositories;

public sealed record LoadedContractRegistrationContext(
    MemberPackage MemberPackage,
    ElectronicContractSnapshot Snapshot,
    string MemberEmail,
    string MemberFullName,
    string MemberCode,
    string PackageName);

public sealed record LoadedContractRenewalContext(
    MemberPackageRenewalHistory RenewalTicket,
    MemberPackage MemberPackage,
    ElectronicContractSnapshot Snapshot,
    string MemberEmail,
    string MemberFullName,
    string MemberCode,
    string PackageName);

public sealed record LoadedContractTransferContext(
    MemberPackageTransferHistory TransferTicket,
    MemberPackage SourceMemberPackage,
    ElectronicContractSnapshot Snapshot,
    string SourceMemberEmail,
    string SourceMemberFullName,
    string SourceMemberCode,
    string TargetMemberEmail,
    string TargetMemberFullName,
    string TargetMemberCode,
    string PackageName);

public interface IElectronicContractSnapshotRepository
{
    Task<Result<LoadedContractRegistrationContext>> LoadForMemberPackageAsync(
        Guid memberPackageId,
        CancellationToken cancellationToken = default);

    Task<Result<LoadedContractRenewalContext>> LoadForRenewalTicketAsync(
        Guid renewalTicketId,
        CancellationToken cancellationToken = default);

    Task<Result<LoadedContractRenewalContext>> LoadForRenewalEntityAsync(
        MemberPackageRenewalHistory renewalTicket,
        CancellationToken cancellationToken = default);

    Task<Result<LoadedContractTransferContext>> LoadForTransferTicketAsync(
        Guid transferTicketId,
        CancellationToken cancellationToken = default);

    Task<Result<LoadedContractTransferContext>> LoadForTransferEntityAsync(
        MemberPackageTransferHistory transferTicket,
        CancellationToken cancellationToken = default);
}
