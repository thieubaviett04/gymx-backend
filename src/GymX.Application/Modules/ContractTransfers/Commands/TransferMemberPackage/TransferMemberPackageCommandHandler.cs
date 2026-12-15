using GymX.Application.Common.Interfaces;
using GymX.Application.Common.Interfaces.ElectronicContracts;
using GymX.Application.Common.Interfaces.Repositories;
using GymX.Application.Common.Utilities;
using GymX.Application.Modules.Contracts.DTOs.Response;
using GymX.Application.Modules.ElectronicContracts.DTOs.Response;
using GymX.Domain.Common.Models;
using GymX.Domain.Constants;
using GymX.Domain.Constants.Contracts;
using GymX.Domain.Entities.Contracts;
using GymX.Domain.Entities.Members;
using GymX.Domain.Entities.Packages;
using GymX.Domain.Errors;
using MediatR;

namespace GymX.Application.Modules.ContractTransfers.Commands.TransferMemberPackage;

public sealed class TransferMemberPackageCommandHandler(
    IMemberRepository memberRepository,
    IMemberPackageRepository memberPackageRepository,
    IPackageRepository packageRepository,
    ITrainerRepository trainerRepository,
    IInvoiceRepository invoiceRepository,
    IContractTransferRepository transferHistoryRepository,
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
    IDateTimeProvider dateTimeProvider)
    : IRequestHandler<TransferMemberPackageCommand, Result<MemberPackageDetailDto>>
{
    public async Task<Result<MemberPackageDetailDto>> Handle(
        TransferMemberPackageCommand command,
        CancellationToken cancellationToken)
    {
        var eligibilityResult = await ValidateEligibilityAsync(command, cancellationToken);
        if (!eligibilityResult.IsSuccess)
            return Result.Failure<MemberPackageDetailDto>(eligibilityResult.Error);

        var (sourcePackage, todayVietnam, transferDate) = eligibilityResult.Value;
        var sourcePaid = await invoiceRepository.GetPaidCoreAmountByPackageIdAsync(sourcePackage.Id, cancellationToken);
        var package = await packageRepository.GetByIdAsync(sourcePackage.PackageId, cancellationToken);
        var packageDetail = await packageRepository.GetPackageDetailByIdAsync(sourcePackage.PackageId, cancellationToken);
        var isPtPackage = sourcePackage.TotalSessions is > 0 || sourcePackage.TrainerId.HasValue
            || packageDetail?.TotalSessions is > 0 || Package.IsPtCategory(packageDetail?.CategoryCode, packageDetail?.CategoryName);

        var trainerResult = await ResolveTrainerUpgradeAsync(sourcePackage, command.TrainerId, isPtPackage, cancellationToken);
        if (!trainerResult.IsSuccess)
            return Result.Failure<MemberPackageDetailDto>(trainerResult.Error);

        var (targetTrainerId, trainerUpgradeFee) = trainerResult.Value;
        var scheduleResult = await ResolveTargetScheduleAsync(
            sourcePackage, command.TargetMemberId, targetTrainerId, command.SequentialPackageId,
            transferDate, command.NewStartDate, command.ActivateImmediately, isPtPackage, todayVietnam, cancellationToken);
        if (!scheduleResult.IsSuccess)
            return Result.Failure<MemberPackageDetailDto>(scheduleResult.Error);

        var actor = await employeeRepository.ResolveActorAsync(command.SalesEmployeeId, currentUserService.UserId, currentUserService.Email, cancellationToken);
        if (actor is null)
            return Result.Failure<MemberPackageDetailDto>(EmployeeErrors.PerformerNotFound);

        var (newStartDate, activateImmediately) = scheduleResult.Value;
        var ticketCode = string.IsNullOrWhiteSpace(command.TicketCode)
            ? await transferHistoryRepository.GenerateNextTransferTicketCodeAsync(todayVietnam, cancellationToken)
            : command.TicketCode;
        var newContractNumber = string.IsNullOrWhiteSpace(command.NewContractNumber)
            ? await memberPackageRepository.GenerateNextContractNumberAsync(todayVietnam, cancellationToken)
            : command.NewContractNumber;

        var transferTicket = MemberPackageTransferHistory.CreateForSignature(
            ticketCode, sourcePackage, command.SequentialPackageId, command.TargetMemberId,
            transferDate, newContractNumber, sourcePaid, newStartDate,
            command.TransferFee, trainerUpgradeFee, command.FeePayer,
            command.ApplyVat, command.VatPercent, command.PriceIncludesVat,
            command.PaymentMethod, actor.Value.UserId, activateImmediately,
            actor.Value.Name, targetTrainerId);

        var loadedResult = await snapshotRepository.LoadForTransferEntityAsync(transferTicket, cancellationToken);
        if (!loadedResult.IsSuccess)
            return Result.Failure<MemberPackageDetailDto>(loadedResult.Error);

        var context = loadedResult.Value;
        var nowUtc = dateTimeProvider.UtcNow;
        var primaryToken = tokenService.GenerateToken(nowUtc);
        var secondaryToken = tokenService.GenerateToken(nowUtc);
        var electronicContract = ElectronicContract.Create(
            ElectronicContractDocumentType.Transfer, transferTicket.Id, transferTicket.SourceMemberId,
            context.Snapshot.ContractNumber, context.SourceMemberEmail, context.Snapshot.TemplateVersion,
            templateBuilder.SerializeSnapshot(context.Snapshot), primaryToken.TokenHash, primaryToken.ExpiresAtUtc,
            transferTicket.TargetMemberId, context.TargetMemberEmail, secondaryToken.TokenHash, secondaryToken.ExpiresAtUtc);

        await unitOfWork.ExecuteInTransactionAsync(async () =>
        {
            await transferHistoryRepository.AddAsync(transferTicket, cancellationToken);
            await electronicContractRepository.AddAsync(electronicContract, cancellationToken);
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }, cancellationToken);

        await resendCooldownStore.SetAsync(ElectronicContractDocumentType.Transfer, transferTicket.Id, ElectronicContractSignerRole.Primary, cancellationToken);
        await resendCooldownStore.SetAsync(ElectronicContractDocumentType.Transfer, transferTicket.Id, ElectronicContractSignerRole.Secondary, cancellationToken);
        await notificationDispatcher.DispatchTransferInvitationAndDisplayAsync(
            electronicContract, context.SourceMemberEmail, context.SourceMemberFullName, context.SourceMemberCode,
            context.TargetMemberEmail, context.TargetMemberFullName, context.TargetMemberCode,
            context.PackageName, context.Snapshot.FinalTotalAmount, primaryToken.SigningUrl, secondaryToken.SigningUrl,
            true, true, cancellationToken);

        var packageDisplay = string.IsNullOrWhiteSpace(package?.Name) ? string.Empty : $" - {NotificationFormatter.PackageLabel(package.Name)}";
        await notificationService.NotifyActivityAsync(
            "Chuyển nhượng hợp đồng",
            $"đã lập phiếu chuyển nhượng {ticketCode} cho hợp đồng {newContractNumber}{packageDisplay} (Chờ 2 hội viên ký biên bản điện tử).",
            NotificationType.Document,
            cancellationToken: cancellationToken);

        var detailDto = await memberPackageRepository.GetMemberPackageDetailDtoAsync(sourcePackage.Id, cancellationToken);
        if (detailDto is null)
            return Result.Failure<MemberPackageDetailDto>(MemberPackageErrors.NotFound);

        detailDto.TransferFee = transferTicket.TotalAmount;
        detailDto.FeePayer = transferTicket.FeePayer;
        detailDto.TicketId = transferTicket.Id;
        detailDto.LastTicketCode = ticketCode;
        detailDto.ElectronicContract = ElectronicContractSummaryDto.FromEntity(
            electronicContract,
            tokenService.BuildVerifyUrl(electronicContract.ContractNumber),
            primaryToken.SigningUrl,
            secondaryToken.SigningUrl);
        return Result.Success(detailDto);
    }

    private async Task<Result<(MemberPackage SourcePackage, DateOnly TodayVietnam, DateOnly TransferDate)>> ValidateEligibilityAsync(
        TransferMemberPackageCommand command,
        CancellationToken cancellationToken)
    {
        if (command.SourceMemberId == command.TargetMemberId)
            return Result.Failure<(MemberPackage, DateOnly, DateOnly)>(MemberPackageErrors.InvalidTargetMember);

        var sourcePackage = await memberPackageRepository.GetByIdAndMemberIdAsync(command.PackageId, command.SourceMemberId, cancellationToken);
        var sourceError = sourcePackage switch
        {
            null => ContractTicketErrors.SourcePackageNotFoundForTransfer,
            { Status: not MemberPackageStatus.Active } => ContractTicketErrors.SourcePackageNotActiveForTransfer,
            _ => null
        };
        if (sourceError is not null)
            return Result.Failure<(MemberPackage, DateOnly, DateOnly)>(sourceError);

        if (await electronicContractRepository.HasUnsignedRegistrationContractAsync(sourcePackage!.Id, cancellationToken))
            return Result.Failure<(MemberPackage, DateOnly, DateOnly)>(ElectronicContractErrors.SignatureRequiredBeforePayment);

        if ((await transferHistoryRepository.GetPendingBySourcePackageIdAsync(sourcePackage.Id, cancellationToken)).Count > 0)
            return Result.Failure<(MemberPackage, DateOnly, DateOnly)>(ElectronicContractErrors.PendingTransferTicketExists);

        var targetMember = await memberRepository.GetByIdAsync(command.TargetMemberId, cancellationToken);
        var targetError = targetMember switch
        {
            null or { IsDeleted: true } => MemberErrors.TargetNotFound,
            { MemberStatus: not MemberStatus.Active } => MemberErrors.TargetStatusRestricted,
            _ => null
        };
        if (targetError is not null)
            return Result.Failure<(MemberPackage, DateOnly, DateOnly)>(targetError);

        var sourceMemberDetail = await memberRepository.GetMemberDetailByIdAsync(command.SourceMemberId, cancellationToken);
        if (string.IsNullOrWhiteSpace(sourceMemberDetail?.Email))
            return Result.Failure<(MemberPackage, DateOnly, DateOnly)>(ElectronicContractErrors.MemberEmailRequired);

        var targetMemberDetail = await memberRepository.GetMemberDetailByIdAsync(command.TargetMemberId, cancellationToken);
        if (string.IsNullOrWhiteSpace(targetMemberDetail?.Email))
            return Result.Failure<(MemberPackage, DateOnly, DateOnly)>(ElectronicContractErrors.SecondaryMemberEmailRequired);

        var todayVietnam = dateTimeProvider.TodayVietnam;
        var transferDate = command.TransferDate ?? todayVietnam;
        if (transferDate > todayVietnam)
            return Result.Failure<(MemberPackage, DateOnly, DateOnly)>(ContractTicketErrors.FutureTransferDateNotAllowed);

        return transferDate >= sourcePackage.EndDate || sourcePackage.GetRemainingDays(transferDate) <= 0
            ? Result.Failure<(MemberPackage, DateOnly, DateOnly)>(ContractTicketErrors.NoRemainingDaysToTransfer(transferDate, sourcePackage.EndDate))
            : Result.Success((sourcePackage, todayVietnam, transferDate));
    }

    private async Task<Result<(Guid? TargetTrainerId, decimal UpgradeFee)>> ResolveTrainerUpgradeAsync(
        MemberPackage sourcePackage,
        Guid? requestedTrainerId,
        bool isPtPackage,
        CancellationToken cancellationToken)
    {
        if (!isPtPackage)
            return Result.Success<(Guid?, decimal)>((sourcePackage.TrainerId, 0m));

        var targetTrainerId = requestedTrainerId switch
        {
            null => sourcePackage.TrainerId,
            var id when id.Value == Guid.Empty => (Guid?)null,
            var id => id
        };

        var targetTrainerPrice = 0m;
        if (targetTrainerId.HasValue)
        {
            var trainer = await trainerRepository.GetByIdAsync(targetTrainerId.Value, cancellationToken);
            if (requestedTrainerId.HasValue && trainer is null)
                return Result.Failure<(Guid?, decimal)>(TrainerErrors.NotFound);

            targetTrainerPrice = trainer?.PricePerSession ?? 0m;
        }

        var sourceTrainerPrice = sourcePackage.TrainerId switch
        {
            null => 0m,
            var id when id == targetTrainerId && targetTrainerPrice > 0m => targetTrainerPrice,
            var id => (await trainerRepository.GetByIdAsync(id.Value, cancellationToken))?.PricePerSession ?? 0m
        };

        var (_, _, trainerUpgradeFee) = sourcePackage.CalculateTrainerUpgradeFee(
            isPtPackage: true,
            sourceTrainerPrice,
            targetTrainerId,
            targetTrainerPrice);

        return Result.Success((targetTrainerId, trainerUpgradeFee));
    }

    private async Task<Result<(DateOnly NewStartDate, bool ActivateImmediately)>> ResolveTargetScheduleAsync(
        MemberPackage sourcePackage,
        Guid targetMemberId,
        Guid? targetTrainerId,
        Guid? sequentialPackageId,
        DateOnly transferDate,
        DateOnly? requestedNewStartDate,
        bool requestActivateImmediately,
        bool isPtPackage,
        DateOnly todayVietnam,
        CancellationToken cancellationToken)
    {
        if (sequentialPackageId.HasValue)
        {
            var sequentialPackage = await memberPackageRepository.GetByIdAndMemberIdAsync(sequentialPackageId.Value, targetMemberId, cancellationToken);
            if (sequentialPackage is null ||
                sequentialPackage.PackageId != sourcePackage.PackageId ||
                sequentialPackage.Status is not (MemberPackageStatus.Active or MemberPackageStatus.Suspended or MemberPackageStatus.Pending))
                return Result.Failure<(DateOnly, bool)>(MemberPackageErrors.InvalidSequentialPackage);

            if (isPtPackage && targetTrainerId != sequentialPackage.TrainerId)
                return Result.Failure<(DateOnly, bool)>(MemberPackageErrors.TrainerMismatchForSequential);

            return Result.Success((sequentialPackage.EndDate.AddDays(1), false));
        }

        var newStartDate = !requestActivateImmediately && requestedNewStartDate.HasValue && requestedNewStartDate.Value > transferDate
            ? requestedNewStartDate.Value
            : transferDate;

        var overlappingTarget = await memberPackageRepository.FindOverlappingTargetPackageAsync(
            targetMemberId, sourcePackage.PackageId, newStartDate, targetTrainerId, isPtPackage, cancellationToken);
        if (overlappingTarget is not null)
            return Result.Failure<(DateOnly, bool)>(ContractTicketErrors.DuplicateTargetPackageOverlap(overlappingTarget.EndDate, isPtPackage));

        return Result.Success((newStartDate, newStartDate <= todayVietnam && requestActivateImmediately));
    }
}
