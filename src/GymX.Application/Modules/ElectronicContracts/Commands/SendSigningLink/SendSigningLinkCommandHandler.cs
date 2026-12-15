using GymX.Application.Common.Interfaces;
using GymX.Application.Common.Interfaces.ElectronicContracts;
using GymX.Application.Common.Interfaces.Repositories;
using GymX.Application.Modules.ElectronicContracts.DTOs.Response;
using GymX.Domain.Common.Models;
using GymX.Domain.Constants;
using GymX.Domain.Constants.Contracts;
using GymX.Domain.Entities.Contracts;
using GymX.Domain.Errors;
using MediatR;

namespace GymX.Application.Modules.ElectronicContracts.Commands.SendSigningLink;

public sealed class SendSigningLinkCommandHandler(
    IElectronicContractRepository electronicContractRepository,
    IElectronicContractSnapshotRepository snapshotRepository,
    IElectronicContractTemplateBuilder templateBuilder,
    IElectronicContractTokenService tokenService,
    IContractLockProvider lockProvider,
    IContractResendCooldownStore resendCooldownStore,
    IContractNotificationDispatcher notificationDispatcher,
    IUnitOfWork unitOfWork,
    IDateTimeProvider dateTimeProvider)
    : IRequestHandler<SendSigningLinkCommand, Result<ElectronicContractSummaryDto>>
{
    public async Task<Result<ElectronicContractSummaryDto>> Handle(
        SendSigningLinkCommand request,
        CancellationToken cancellationToken)
    {
        var normalizedType = ElectronicContractDocumentType.NormalizeSignableType(request.DocumentType);
        return normalizedType switch
        {
            ElectronicContractDocumentType.Registration => await IssueRegistrationLinkAsync(request.ReferenceId, request.EnforceCooldown, cancellationToken),
            ElectronicContractDocumentType.Renewal => await IssueRenewalLinkAsync(request.ReferenceId, request.EnforceCooldown, cancellationToken),
            ElectronicContractDocumentType.Transfer => await IssueTransferLinkAsync(request.ReferenceId, request.SignerRole, request.EnforceCooldown, cancellationToken),
            _ => Result.Failure<ElectronicContractSummaryDto>(ElectronicContractErrors.InvalidDocumentType)
        };
    }

    private async Task<Result<ElectronicContractSummaryDto>> IssueRegistrationLinkAsync(
        Guid memberPackageId,
        bool enforceCooldown,
        CancellationToken cancellationToken)
    {
        var loadedResult = await snapshotRepository.LoadForMemberPackageAsync(memberPackageId, cancellationToken);
        if (!loadedResult.IsSuccess)
            return Result.Failure<ElectronicContractSummaryDto>(loadedResult.Error);

        var context = loadedResult.Value;
        if (context.MemberPackage.Status is MemberPackageStatus.Cancelled or MemberPackageStatus.Expired)
            return Result.Failure<ElectronicContractSummaryDto>(ElectronicContractErrors.CannotResendForCancelledPackage);

        return await IssueSingleSignerLinkAsync(
            ElectronicContractDocumentType.Registration,
            context.MemberPackage.Id,
            context.MemberPackage.MemberId,
            context.Snapshot,
            context.MemberEmail,
            context.MemberFullName,
            context.MemberCode,
            context.PackageName,
            enforceCooldown,
            cancellationToken);
    }

    private async Task<Result<ElectronicContractSummaryDto>> IssueRenewalLinkAsync(
        Guid renewalTicketId,
        bool enforceCooldown,
        CancellationToken cancellationToken)
    {
        var loadedResult = await snapshotRepository.LoadForRenewalTicketAsync(renewalTicketId, cancellationToken);
        if (!loadedResult.IsSuccess)
            return Result.Failure<ElectronicContractSummaryDto>(loadedResult.Error);

        var context = loadedResult.Value;
        if (context.RenewalTicket.Status == RenewalTicketStatus.Cancelled)
            return Result.Failure<ElectronicContractSummaryDto>(ElectronicContractErrors.CannotResendForCancelledPackage);

        return await IssueSingleSignerLinkAsync(
            ElectronicContractDocumentType.Renewal,
            context.RenewalTicket.Id,
            context.RenewalTicket.MemberId,
            context.Snapshot,
            context.MemberEmail,
            context.MemberFullName,
            context.MemberCode,
            context.PackageName,
            enforceCooldown,
            cancellationToken);
    }

    private async Task<Result<ElectronicContractSummaryDto>> IssueSingleSignerLinkAsync(
        string documentType,
        Guid referenceId,
        Guid memberId,
        ElectronicContractSnapshot snapshot,
        string memberEmail,
        string memberFullName,
        string memberCode,
        string packageName,
        bool enforceCooldown,
        CancellationToken cancellationToken)
    {
        var existingContract = await electronicContractRepository.GetByReferenceAsync(documentType, referenceId, cancellationToken);
        if (existingContract is not null && existingContract.IsSigned())
            return Result.Failure<ElectronicContractSummaryDto>(ElectronicContractErrors.CannotResendForSignedContract);

        if (enforceCooldown && await resendCooldownStore.IsActiveAsync(documentType, referenceId, ElectronicContractSignerRole.Primary, cancellationToken))
            return Result.Failure<ElectronicContractSummaryDto>(ElectronicContractErrors.ResendSigningLinkCooldownActive);

        var generatedToken = tokenService.GenerateToken(dateTimeProvider.UtcNow);
        var serializedSnapshot = templateBuilder.SerializeSnapshot(snapshot);
        var targetContract = existingContract;

        if (targetContract is null)
        {
            targetContract = ElectronicContract.Create(
                documentType, referenceId, memberId, snapshot.ContractNumber, memberEmail,
                snapshot.TemplateVersion, serializedSnapshot, generatedToken.TokenHash, generatedToken.ExpiresAtUtc);
            await electronicContractRepository.AddAsync(targetContract, cancellationToken);
        }
        else
        {
            targetContract.IssueNewSigningToken(generatedToken.TokenHash, generatedToken.ExpiresAtUtc, memberEmail, serializedSnapshot);
            electronicContractRepository.Update(targetContract);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        await resendCooldownStore.SetAsync(documentType, referenceId, ElectronicContractSignerRole.Primary, cancellationToken);
        await notificationDispatcher.DispatchSingleInvitationAndDisplayAsync(
            targetContract, memberEmail, memberFullName, memberCode, packageName,
            snapshot.FinalTotalAmount, generatedToken.SigningUrl, cancellationToken);

        return Result.Success(ElectronicContractSummaryDto.FromEntity(
            targetContract, tokenService.BuildVerifyUrl(targetContract.ContractNumber), generatedToken.SigningUrl));
    }

    private async Task<Result<ElectronicContractSummaryDto>> IssueTransferLinkAsync(
        Guid transferTicketId,
        string? requestedSignerRole,
        bool enforceCooldown,
        CancellationToken cancellationToken)
    {
        var loadedResult = await snapshotRepository.LoadForTransferTicketAsync(transferTicketId, cancellationToken);
        if (!loadedResult.IsSuccess)
            return Result.Failure<ElectronicContractSummaryDto>(loadedResult.Error);

        var context = loadedResult.Value;
        if (context.TransferTicket.Status == TransferTicketStatus.Cancelled)
            return Result.Failure<ElectronicContractSummaryDto>(ElectronicContractErrors.CannotResendForCancelledPackage);

        var existingContract = await electronicContractRepository.GetByReferenceAsync(
            ElectronicContractDocumentType.Transfer, transferTicketId, cancellationToken);
        var contractLock = lockProvider.GetLock(existingContract?.Id ?? transferTicketId);
        await contractLock.WaitAsync(cancellationToken);
        try
        {
            if (existingContract is not null)
                await electronicContractRepository.ReloadAsync(existingContract, cancellationToken);

            var planResult = existingContract is not null
                ? existingContract.ResolveTransferResendPlan(requestedSignerRole)
                : Result.Success((IssuePrimary: true, IssueSecondary: true, CanUpdateSnapshot: true));
            if (!planResult.IsSuccess)
                return Result.Failure<ElectronicContractSummaryDto>(planResult.Error);

            var (issuePrimary, issueSecondary, canUpdateSnapshot) = planResult.Value;
            if (enforceCooldown && await IsTransferCooldownActiveAsync(transferTicketId, issuePrimary, issueSecondary, cancellationToken))
                return Result.Failure<ElectronicContractSummaryDto>(ElectronicContractErrors.ResendSigningLinkCooldownActive);

            var nowUtc = dateTimeProvider.UtcNow;
            var primaryToken = issuePrimary ? tokenService.GenerateToken(nowUtc) : null;
            var secondaryToken = issueSecondary ? tokenService.GenerateToken(nowUtc) : null;
            var serializedSnapshot = canUpdateSnapshot ? templateBuilder.SerializeSnapshot(context.Snapshot) : null;

            ElectronicContract targetContract;
            if (existingContract is null)
            {
                targetContract = ElectronicContract.Create(
                    ElectronicContractDocumentType.Transfer, context.TransferTicket.Id, context.TransferTicket.SourceMemberId,
                    context.Snapshot.ContractNumber, context.SourceMemberEmail, context.Snapshot.TemplateVersion,
                    serializedSnapshot!, primaryToken!.TokenHash, primaryToken.ExpiresAtUtc,
                    context.TransferTicket.TargetMemberId, context.TargetMemberEmail,
                    secondaryToken!.TokenHash, secondaryToken.ExpiresAtUtc);
                await electronicContractRepository.AddAsync(targetContract, cancellationToken);
            }
            else
            {
                existingContract.RotateDualSigningTokens(
                    primaryToken?.TokenHash, primaryToken?.ExpiresAtUtc, context.SourceMemberEmail,
                    secondaryToken?.TokenHash, secondaryToken?.ExpiresAtUtc, context.TargetMemberEmail,
                    serializedSnapshot);
                electronicContractRepository.Update(existingContract);
                targetContract = existingContract;
            }

            await unitOfWork.SaveChangesAsync(cancellationToken);

            if (issuePrimary)
                await resendCooldownStore.SetAsync(ElectronicContractDocumentType.Transfer, transferTicketId, ElectronicContractSignerRole.Primary, cancellationToken);
            if (issueSecondary)
                await resendCooldownStore.SetAsync(ElectronicContractDocumentType.Transfer, transferTicketId, ElectronicContractSignerRole.Secondary, cancellationToken);

            await notificationDispatcher.DispatchTransferInvitationAndDisplayAsync(
                targetContract, context.SourceMemberEmail, context.SourceMemberFullName, context.SourceMemberCode,
                context.TargetMemberEmail, context.TargetMemberFullName, context.TargetMemberCode,
                context.PackageName, context.Snapshot.FinalTotalAmount, primaryToken?.SigningUrl,
                secondaryToken?.SigningUrl, issuePrimary, issueSecondary, cancellationToken);

            return Result.Success(ElectronicContractSummaryDto.FromEntity(
                targetContract, tokenService.BuildVerifyUrl(targetContract.ContractNumber),
                primaryToken?.SigningUrl, secondaryToken?.SigningUrl));
        }
        finally
        {
            contractLock.Release();
        }
    }

    private async Task<bool> IsTransferCooldownActiveAsync(
        Guid transferTicketId,
        bool checkPrimary,
        bool checkSecondary,
        CancellationToken cancellationToken)
    {
        if (checkPrimary && await resendCooldownStore.IsActiveAsync(ElectronicContractDocumentType.Transfer, transferTicketId, ElectronicContractSignerRole.Primary, cancellationToken))
            return true;

        return checkSecondary && await resendCooldownStore.IsActiveAsync(ElectronicContractDocumentType.Transfer, transferTicketId, ElectronicContractSignerRole.Secondary, cancellationToken);
    }
}
