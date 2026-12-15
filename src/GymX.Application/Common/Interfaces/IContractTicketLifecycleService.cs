using GymX.Application.Modules.Payments.DTOs;
using GymX.Domain.Entities.Members;

namespace GymX.Application.Common.Interfaces;

public interface IContractTicketLifecycleService
{
    void ActivateFreezeTicket(
        MemberPackageFreezeHistory freezeTicket,
        MemberPackage memberPackage,
        decimal paidAmount,
        bool activateImmediately);

    void ActivateRenewalTicket(
        MemberPackageRenewalHistory renewalTicket,
        MemberPackage memberPackage,
        decimal paidAmount,
        PackageRenewalPaymentPayload? payload);

    void RevertRenewalOnCancel(
        MemberPackageRenewalHistory renewalTicket,
        MemberPackage? memberPackage,
        string? reason,
        string? cancelledByName);

    Task<bool> MaterializeOrActivateTransferTicketAsync(
        MemberPackageTransferHistory transferTicket,
        MemberPackage sourcePackage,
        decimal paidAmount,
        Guid? actingUserId,
        string? actorName,
        CancellationToken cancellationToken);

    Task RevertTransferOnCancelAsync(
        MemberPackageTransferHistory transferTicket,
        string? reason,
        string? cancelledByName,
        CancellationToken cancellationToken);
}
