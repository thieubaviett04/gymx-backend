using GymX.Application.Common.Utilities;
using GymX.Application.Common.Interfaces;
using GymX.Application.Common.Interfaces.ElectronicContracts;
using GymX.Application.Common.Interfaces.Repositories;
using GymX.Application.Modules.Contracts.DTOs.Response;
using GymX.Application.Modules.ElectronicContracts.DTOs.Response;
using GymX.Domain.Common.Models;
using GymX.Domain.Constants;
using GymX.Domain.Constants.Contracts;
using GymX.Domain.Entities.Contracts;
using GymX.Domain.Entities.Members;
using GymX.Domain.Errors;
using MediatR;

namespace GymX.Application.Modules.ContractRenewals.Commands.RenewMemberPackage;

public sealed class RenewMemberPackageCommandHandler(
    IMemberRepository memberRepository,
    IMemberPackageRepository memberPackageRepository,
    IPackageRepository packageRepository,
    IContractRenewalRepository renewalHistoryRepository,
    ICurrentUserService currentUserService,
    INotificationService notificationService,
    IUnitOfWork unitOfWork,
    IEmployeeRepository employeeRepository,
    IElectronicContractRepository electronicContractRepository,
    IElectronicContractSnapshotRepository snapshotRepository,
    IElectronicContractTemplateBuilder templateBuilder,
    IElectronicContractTokenService tokenService,
    IContractResendCooldownStore resendCooldownStore,
    IContractNotificationDispatcher notificationDispatcher,
    IDateTimeProvider dateTimeProvider,
    ITrainerRepository? trainerRepository = null)
    : IRequestHandler<RenewMemberPackageCommand, Result<MemberPackageDetailDto>>
{
    public async Task<Result<MemberPackageDetailDto>> Handle(
        RenewMemberPackageCommand command,
        CancellationToken cancellationToken)
    {
        var member = await memberRepository.GetByIdAsync(command.MemberId, cancellationToken);
        if (member is null || member.IsDeleted)
            return Result.Failure<MemberPackageDetailDto>(MemberErrors.NotFound);

        if (member.MemberStatus != MemberStatus.Active)
            return Result.Failure<MemberPackageDetailDto>(MemberErrors.StatusRestricted);

        var memberPackage = await memberPackageRepository.ResolveRenewalTargetAsync(member.Id, command.PackageId, cancellationToken);
        if (memberPackage is null)
            return Result.Failure<MemberPackageDetailDto>(ContractTicketErrors.NoPackageAvailableToRenew);

        if (memberPackage.Status == MemberPackageStatus.Locked)
            return Result.Failure<MemberPackageDetailDto>(MemberPackageErrors.LockedByViolation);

        if (memberPackage.Status is MemberPackageStatus.PendingSignature or MemberPackageStatus.PendingPayment or MemberPackageStatus.Cancelled or MemberPackageStatus.TransferredOut)
            return Result.Failure<MemberPackageDetailDto>(MemberPackageErrors.CannotRenewPendingOrInactive);

        if (await electronicContractRepository.HasUnsignedRegistrationContractAsync(memberPackage.Id, cancellationToken))
            return Result.Failure<MemberPackageDetailDto>(MemberPackageErrors.CannotRenewPendingOrInactive);

        if ((await renewalHistoryRepository.GetPendingByPackageIdAsync(memberPackage.Id, cancellationToken)).Count > 0)
            return Result.Failure<MemberPackageDetailDto>(ElectronicContractErrors.PendingRenewalTicketExists);

        var memberDetail = await memberRepository.GetMemberDetailByIdAsync(member.Id, cancellationToken);
        if (string.IsNullOrWhiteSpace(memberDetail?.Email))
            return Result.Failure<MemberPackageDetailDto>(ElectronicContractErrors.MemberEmailRequired);

        var package = await packageRepository.GetByIdAsync(memberPackage.PackageId, cancellationToken);
        decimal? trainerPricePerSession = null;
        if (memberPackage.TrainerId.HasValue && trainerRepository is not null)
        {
            var trainer = await trainerRepository.GetByIdAsync(memberPackage.TrainerId.Value, cancellationToken);
            trainerPricePerSession = trainer?.PricePerSession;
        }
        var todayVietnam = dateTimeProvider.TodayVietnam;
        var extensionDate = command.ExtensionDate ?? todayVietnam;
        if (extensionDate < todayVietnam)
            return Result.Failure<MemberPackageDetailDto>(MemberPackageErrors.PastExtensionDateNotAllowed);

        var actor = await employeeRepository.ResolveActorAsync(command.SalesEmployeeId, currentUserService.UserId, currentUserService.Email, cancellationToken);
        if (actor is null)
            return Result.Failure<MemberPackageDetailDto>(EmployeeErrors.PerformerNotFound);

        var ticketCode = string.IsNullOrWhiteSpace(command.TicketCode)
            ? await renewalHistoryRepository.GenerateNextRenewalTicketCodeAsync(todayVietnam, cancellationToken)
            : command.TicketCode;
        var renewalNumber = await renewalHistoryRepository.CountByPackageIdAsync(memberPackage.Id, cancellationToken) + 1;

        var renewalTicket = MemberPackageRenewalHistory.CreateForSignature(
            ticketCode, memberPackage, package, renewalNumber, extensionDate, todayVietnam,
            command.RenewalType, command.ExtensionMonths, command.ExtensionDays, command.NewEndDate,
            command.AdditionalSessions, command.Price, command.DiscountPercent, command.DiscountAmount,
            command.ApplyVat, command.VatPercent, command.PriceIncludesVat,
            command.PaymentMethod, actor.Value.UserId, command.Note, actor.Value.Name, command.ActivateImmediately,
            trainerPricePerSession);

        var loadedResult = await snapshotRepository.LoadForRenewalEntityAsync(renewalTicket, cancellationToken);
        if (!loadedResult.IsSuccess)
            return Result.Failure<MemberPackageDetailDto>(loadedResult.Error);

        var context = loadedResult.Value;
        var generatedToken = tokenService.GenerateToken(dateTimeProvider.UtcNow);
        var electronicContract = ElectronicContract.Create(
            ElectronicContractDocumentType.Renewal,
            renewalTicket.Id,
            renewalTicket.MemberId,
            context.Snapshot.ContractNumber,
            context.MemberEmail,
            context.Snapshot.TemplateVersion,
            templateBuilder.SerializeSnapshot(context.Snapshot),
            generatedToken.TokenHash,
            generatedToken.ExpiresAtUtc);

        await unitOfWork.ExecuteInTransactionAsync(async () =>
        {
            await renewalHistoryRepository.AddAsync(renewalTicket, cancellationToken);
            await electronicContractRepository.AddAsync(electronicContract, cancellationToken);
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }, cancellationToken);

        await resendCooldownStore.SetAsync(
            ElectronicContractDocumentType.Renewal,
            renewalTicket.Id,
            ElectronicContractSignerRole.Primary,
            cancellationToken);
        await notificationDispatcher.DispatchSingleInvitationAndDisplayAsync(
            electronicContract,
            context.MemberEmail,
            context.MemberFullName,
            context.MemberCode,
            context.PackageName,
            context.Snapshot.FinalTotalAmount,
            generatedToken.SigningUrl,
            cancellationToken);

        var packageDisplay = string.IsNullOrWhiteSpace(package?.Name) ? string.Empty : $" - {NotificationFormatter.PackageLabel(package.Name)}";
        var contractDisplay = string.IsNullOrWhiteSpace(memberPackage.ContractNumber) ? string.Empty : $" ({memberPackage.ContractNumber})";
        await notificationService.NotifyActivityAsync(
            "Gia hạn hợp đồng",
            $"đã lập phiếu gia hạn {ticketCode}{packageDisplay}{contractDisplay} (Chờ hội viên ký phụ lục điện tử).",
            NotificationType.Document,
            cancellationToken: cancellationToken);

        var detailDto = await memberPackageRepository.GetMemberPackageDetailDtoAsync(memberPackage.Id, cancellationToken);
        if (detailDto is null)
            return Result.Failure<MemberPackageDetailDto>(MemberPackageErrors.NotFound);

        detailDto.TicketId = renewalTicket.Id;
        detailDto.LastTicketCode = ticketCode;
        detailDto.ElectronicContract = ElectronicContractSummaryDto.FromEntity(
            electronicContract,
            tokenService.BuildVerifyUrl(electronicContract.ContractNumber));
        return Result.Success(detailDto);
    }
}
