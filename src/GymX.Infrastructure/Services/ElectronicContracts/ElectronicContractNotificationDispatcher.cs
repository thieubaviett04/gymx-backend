using GymX.Application.Common.Interfaces;
using GymX.Application.Common.Interfaces.ElectronicContracts;
using GymX.Domain.Constants;
using GymX.Domain.Constants.Contracts;
using GymX.Domain.Entities.Contracts;
using GymX.Infrastructure.Services.ElectronicContracts.Abstractions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace GymX.Infrastructure.Services.ElectronicContracts;

public sealed class ElectronicContractNotificationDispatcher(
    IServiceScopeFactory serviceScopeFactory,
    IContractRealtimeNotifier realtimeNotifier,
    INotificationService notificationService,
    ILogger<ElectronicContractNotificationDispatcher> logger) : IContractNotificationDispatcher
{
    public async Task DispatchSingleInvitationAndDisplayAsync(
        ElectronicContract contract,
        string memberEmail,
        string memberFullName,
        string memberCode,
        string packageName,
        decimal finalTotalAmount,
        string signingUrl,
        CancellationToken cancellationToken = default)
    {
        var contractNumber = contract.ContractNumber;
        var documentType = contract.DocumentType;
        var expiresAtUtc = contract.SigningTokenExpiresAtUtc;

        DispatchBackgroundEmail(
            emailComposer => emailComposer.SendSigningInvitationAsync(
                memberEmail: memberEmail,
                memberFullName: memberFullName,
                contractNumber: contractNumber,
                packageName: packageName,
                finalTotalAmount: finalTotalAmount,
                signingUrl: signingUrl,
                expiresAtUtc: expiresAtUtc,
                cancellationToken: CancellationToken.None,
                documentType: documentType),
            $"Không thể gửi Email mời ký cho {contractNumber}");

        await TryPublishRealtimeAsync(
            () => realtimeNotifier.NotifyContractSigningRequestedAsync(new ContractSigningDisplayPayload(
                MemberPackageId: contract.ReferenceId,
                ElectronicContractId: contract.Id,
                ContractNumber: contract.ContractNumber,
                MemberFullName: memberFullName,
                MemberCode: memberCode,
                PackageName: packageName,
                FinalTotalAmount: finalTotalAmount,
                SigningUrl: signingUrl,
                ExpiresAtUtc: contract.SigningTokenExpiresAtUtc,
                DocumentType: contract.DocumentType),
                cancellationToken),
            $"Không thể đẩy trạng thái chờ ký lên màn hình phụ cho {contract.ContractNumber}");
    }

    public async Task DispatchTransferInvitationAndDisplayAsync(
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
        CancellationToken cancellationToken = default)
    {
        var contractNumber = contract.ContractNumber;
        var primaryExpiresAt = contract.SigningTokenExpiresAtUtc;
        var secondaryExpiresAt = contract.SecondarySigningTokenExpiresAtUtc ?? contract.SigningTokenExpiresAtUtc;

        if (sendPrimaryEmail && !string.IsNullOrWhiteSpace(primarySigningUrl))
        {
            DispatchBackgroundEmail(
                emailComposer => emailComposer.SendSigningInvitationAsync(
                    memberEmail: sourceMemberEmail,
                    memberFullName: sourceMemberFullName,
                    contractNumber: contractNumber,
                    packageName: packageName,
                    finalTotalAmount: finalTotalAmount,
                    signingUrl: primarySigningUrl,
                    expiresAtUtc: primaryExpiresAt,
                    cancellationToken: CancellationToken.None,
                    documentType: ElectronicContractDocumentType.Transfer,
                    signerRoleLabel: ElectronicContractSignerRoleLabels.TransferPrimary),
                $"Không thể gửi Email mời ký cho Bên chuyển ({contractNumber})");
        }

        if (sendSecondaryEmail && !string.IsNullOrWhiteSpace(secondarySigningUrl))
        {
            DispatchBackgroundEmail(
                emailComposer => emailComposer.SendSigningInvitationAsync(
                    memberEmail: targetMemberEmail,
                    memberFullName: targetMemberFullName,
                    contractNumber: contractNumber,
                    packageName: packageName,
                    finalTotalAmount: finalTotalAmount,
                    signingUrl: secondarySigningUrl,
                    expiresAtUtc: secondaryExpiresAt,
                    cancellationToken: CancellationToken.None,
                    documentType: ElectronicContractDocumentType.Transfer,
                    signerRoleLabel: ElectronicContractSignerRoleLabels.TransferSecondary),
                $"Không thể gửi Email mời ký cho Bên nhận ({contractNumber})");
        }

        await TryPublishRealtimeAsync(
            () => realtimeNotifier.NotifyContractSigningRequestedAsync(new ContractSigningDisplayPayload(
                MemberPackageId: contract.ReferenceId,
                ElectronicContractId: contract.Id,
                ContractNumber: contract.ContractNumber,
                MemberFullName: sourceMemberFullName,
                MemberCode: sourceMemberCode,
                PackageName: packageName,
                FinalTotalAmount: finalTotalAmount,
                SigningUrl: primarySigningUrl ?? string.Empty,
                ExpiresAtUtc: contract.SigningTokenExpiresAtUtc,
                DocumentType: ElectronicContractDocumentType.Transfer,
                SecondaryMemberFullName: targetMemberFullName,
                SecondaryMemberCode: targetMemberCode,
                SecondarySigningUrl: secondarySigningUrl,
                PrimarySignedAtUtc: contract.PrimarySignedAtUtc,
                SecondarySignedAtUtc: contract.SecondarySignedAtUtc),
                cancellationToken),
            $"Không thể đẩy trạng thái chờ ký 3 bên lên màn hình phụ cho {contract.ContractNumber}");
    }

    public async Task NotifyPartialSigningAsync(
        ElectronicContract contract,
        ElectronicContractSnapshot snapshot,
        string signerRole,
        string signerFullName,
        DateTime signedAtUtc,
        CancellationToken cancellationToken = default)
    {
        await TryPublishRealtimeAsync(
            () => realtimeNotifier.NotifyContractPartiallySignedAsync(new ContractSignedRealtimePayload(
                MemberPackageId: contract.ReferenceId,
                ElectronicContractId: contract.Id,
                ContractNumber: contract.ContractNumber,
                MemberFullName: signerFullName,
                SignedAtUtc: signedAtUtc,
                DocumentHashSha256: string.Empty,
                DocumentType: contract.DocumentType,
                Status: contract.Status,
                SignedByRole: signerRole,
                PrimarySignedAtUtc: contract.PrimarySignedAtUtc,
                SecondarySignedAtUtc: contract.SecondarySignedAtUtc),
                cancellationToken),
            $"Không thể phát sự kiện SignalR ký 1/2 cho chứng từ {contract.ContractNumber}");

        var roleText = string.Equals(signerRole, ElectronicContractSignerRole.Secondary, StringComparison.OrdinalIgnoreCase)
            ? "Bên nhận chuyển nhượng"
            : "Bên chuyển nhượng";
        await TryNotifyActivityAsync(
            "Đã ký 1/2 biên bản chuyển nhượng",
            $"{roleText} ({signerFullName}) đã xác nhận ký biên bản {contract.ContractNumber} ({snapshot.PackageName}). Đang chờ bên còn lại ký.",
            $"Không thể ghi nhận thông báo nội bộ ký 1/2 cho {contract.ContractNumber}",
            cancellationToken);
    }

    public async Task NotifyFullSigningAndDispatchEmailsAsync(
        ElectronicContract contract,
        ElectronicContractSnapshot snapshot,
        string signerRole,
        DateTime signedAtUtc,
        string documentHashSha256,
        string verifyUrl,
        byte[] signedPdfBytes,
        CancellationToken cancellationToken = default)
    {
        await TryPublishRealtimeAsync(
            () => realtimeNotifier.NotifyContractSignedAsync(new ContractSignedRealtimePayload(
                MemberPackageId: contract.ReferenceId,
                ElectronicContractId: contract.Id,
                ContractNumber: contract.ContractNumber,
                MemberFullName: snapshot.MemberFullName,
                SignedAtUtc: signedAtUtc,
                DocumentHashSha256: documentHashSha256,
                DocumentType: contract.DocumentType,
                Status: contract.Status,
                SignedByRole: signerRole,
                PrimarySignedAtUtc: contract.PrimarySignedAtUtc,
                SecondarySignedAtUtc: contract.SecondarySignedAtUtc),
                cancellationToken),
            $"Không thể phát sự kiện SignalR sau khi ký {contract.ContractNumber}");

        var activityTitle = contract.DocumentType.ToUpperInvariant() switch
        {
            ElectronicContractDocumentType.Renewal => "Hội viên đã ký phụ lục gia hạn",
            ElectronicContractDocumentType.Transfer => "Hoàn tất ký 3 bên biên bản chuyển nhượng",
            _ => "Hội viên đã ký hợp đồng điện tử"
        };
        var activityContent = contract.RequiresDualSignature()
            ? $"cả hai bên ({snapshot.MemberFullName} và {snapshot.SecondaryMemberFullName}) đã hoàn tất ký số biên bản chuyển nhượng {contract.ContractNumber} ({snapshot.PackageName})."
            : $"hội viên {snapshot.MemberFullName} đã ký số thành công {contract.ContractNumber} ({snapshot.PackageName}).";

        await TryNotifyActivityAsync(
            activityTitle,
            activityContent,
            $"Không thể ghi nhận thông báo nội bộ cho {contract.ContractNumber}",
            cancellationToken);

        var recipients = new List<(string Email, string FullName)>
        {
            (contract.MemberEmail, snapshot.MemberFullName)
        };

        if (contract.RequiresDualSignature() && !string.IsNullOrWhiteSpace(contract.SecondaryMemberEmail))
        {
            recipients.Add((
                contract.SecondaryMemberEmail,
                snapshot.SecondaryMemberFullName ?? "Hội viên nhận chuyển nhượng"));
        }

        var contractNumber = contract.ContractNumber;
        var packageName = snapshot.PackageName;
        var documentType = contract.DocumentType;

        foreach (var (email, fullName) in recipients)
        {
            DispatchBackgroundEmail(
                emailComposer => emailComposer.SendSignedContractPdfAsync(
                    memberEmail: email,
                    memberFullName: fullName,
                    contractNumber: contractNumber,
                    packageName: packageName,
                    signedAtUtc: signedAtUtc,
                    documentHashSha256: documentHashSha256,
                    verifyUrl: verifyUrl,
                    signedPdfBytes: signedPdfBytes,
                    cancellationToken: CancellationToken.None,
                    documentType: documentType),
                $"Gửi Email đính kèm PDF đã ký số thất bại cho {contractNumber} tới {email}");
        }
    }

    private void DispatchBackgroundEmail(
        Func<IElectronicContractEmailComposer, Task> sendAction,
        string errorMessage)
    {
        _ = Task.Run(async () =>
        {
            try
            {
                using var scope = serviceScopeFactory.CreateScope();
                var scopedEmailComposer = scope.ServiceProvider.GetRequiredService<IElectronicContractEmailComposer>();
                await sendAction(scopedEmailComposer);
            }
            catch (Exception emailException)
            {
                logger.LogError(emailException, "{ErrorMessage}", errorMessage);
            }
        }, CancellationToken.None);
    }

    private async Task TryPublishRealtimeAsync(Func<Task> publishAction, string errorMessage)
    {
        try
        {
            await publishAction();
        }
        catch (Exception realtimeException)
        {
            logger.LogError(realtimeException, "{ErrorMessage}", errorMessage);
        }
    }

    private async Task TryNotifyActivityAsync(
        string title,
        string content,
        string errorMessage,
        CancellationToken cancellationToken)
    {
        try
        {
            await notificationService.NotifyActivityAsync(
                title,
                content,
                NotificationType.Document,
                cancellationToken: cancellationToken);
        }
        catch (Exception notifyException)
        {
            logger.LogError(notifyException, "{ErrorMessage}", errorMessage);
        }
    }
}
