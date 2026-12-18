using GymX.Application.Common.Utilities;
using GymX.Application.Common.Interfaces;
using GymX.Application.Common.Interfaces.Repositories;
using GymX.Application.Modules.Contracts.DTOs.Response;
using GymX.Application.Modules.ElectronicContracts.Commands.RefreshPendingElectronicContract;
using GymX.Domain.Common.Models;
using GymX.Domain.Constants;
using GymX.Domain.Constants.Contracts;
using GymX.Domain.Entities.Employees;
using GymX.Domain.Entities.Members;
using GymX.Domain.Errors;
using MediatR;

namespace GymX.Application.Modules.Contracts.Commands.UpdateMemberPackage;

public sealed class UpdateMemberPackageCommandHandler(
    IMemberRepository memberRepository,
    IMemberPackageRepository memberPackageRepository,
    INotificationService notificationService,
    IUnitOfWork unitOfWork,
    IElectronicContractRepository? electronicContractRepository = null,
    ISender? sender = null,
    IPackageRepository? packageRepository = null,
    ITrainerRepository? trainerRepository = null,
    IEmployeeRepository? employeeRepository = null)
    : IRequestHandler<UpdateMemberPackageCommand, Result<MemberPackageDetailDto>>
{
    public async Task<Result<MemberPackageDetailDto>> Handle(
        UpdateMemberPackageCommand command,
        CancellationToken cancellationToken)
    {
        var member = await memberRepository.GetByIdAsync(command.MemberId, cancellationToken);
        if (member is null || member.IsDeleted)
            return Result.Failure<MemberPackageDetailDto>(MemberErrors.NotFound);

        var memberPackage = await memberPackageRepository.GetByIdAsync(command.PackageId, cancellationToken);
        if (memberPackage is null || memberPackage.MemberId != command.MemberId)
            return Result.Failure<MemberPackageDetailDto>(MemberPackageErrors.NotFound);

        var hasUnsignedElectronicContract = false;
        if (electronicContractRepository is not null)
        {
            var hasSigned = await electronicContractRepository.HasSignedRegistrationContractAsync(memberPackage.Id, cancellationToken);
            if (hasSigned && HasLockedContractFieldChanges(command, memberPackage))
                return Result.Failure<MemberPackageDetailDto>(ElectronicContractErrors.ContractLockedAfterSigning);

            if (!hasSigned)
                hasUnsignedElectronicContract = await electronicContractRepository.HasUnsignedRegistrationContractAsync(memberPackage.Id, cancellationToken);
        }

        var isPendingCommercialState = memberPackage.Status is MemberPackageStatus.PendingSignature or MemberPackageStatus.PendingPayment;
        if (command.NewPackageId.HasValue && command.NewPackageId.Value != memberPackage.PackageId && !isPendingCommercialState)
            return Result.Failure<MemberPackageDetailDto>(MemberPackageErrors.CannotChangePackageAfterSigning);

        Guid? resolvedSalesUserId = command.SalesEmployeeId;
        if (command.SalesEmployeeId.HasValue && command.SalesEmployeeId.Value != Guid.Empty && employeeRepository is not null)
        {
            var matchedEmployee = await employeeRepository.GetByIdAsync(command.SalesEmployeeId.Value, cancellationToken);
            if (matchedEmployee is not null && !matchedEmployee.IsDeleted)
            {
                resolvedSalesUserId = matchedEmployee.UserId;
            }
        }
        else if (command.SalesEmployeeId == Guid.Empty)
        {
            resolvedSalesUserId = null;
        }

        if (isPendingCommercialState && packageRepository is not null)
        {
            var commercialResult = await ApplyPendingCommercialUpdateAsync(memberPackage, command, resolvedSalesUserId, hasUnsignedElectronicContract, cancellationToken);
            if (!commercialResult.IsSuccess)
                return Result.Failure<MemberPackageDetailDto>(commercialResult.Error);
        }
        else
        {
            if (command.StartDate.HasValue)
                memberPackage.RescheduleStartDate(command.StartDate.Value);
            if (command.TrainerId.HasValue)
                memberPackage.AssignTrainer(command.TrainerId.Value == Guid.Empty ? null : command.TrainerId);

            memberPackage.UpdateAdministrativeDetails(
                resolvedSalesUserId, command.SalesEmployeeId.HasValue, command.ContractDate,
                hasUnsignedElectronicContract ? null : command.CustomerSignedDate,
                command.BonusMonths, command.BonusDays, command.BonusSessions, command.Terms, command.Note);
            memberPackage.UpdatePendingPricing(
                command.DiscountPercent, command.DiscountAmount, command.CouponCode,
                command.PromotionName, command.ApplyVat, command.VatPercent);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        if (hasUnsignedElectronicContract && sender is not null)
        {
            await sender.Send(
                new RefreshPendingElectronicContractCommand(ElectronicContractDocumentType.Registration, memberPackage.Id),
                cancellationToken);
        }

        var contractRef = string.IsNullOrWhiteSpace(memberPackage.ContractNumber) ? "gói tập" : memberPackage.ContractNumber;
        await notificationService.NotifyActivityAsync(
            "Cập nhật hợp đồng gói tập",
            $"đã cập nhật hợp đồng {contractRef} ({member.MemberCode}).",
            NotificationType.Document,
            cancellationToken: cancellationToken);

        var dto = await memberPackageRepository.GetMemberPackageDetailDtoAsync(memberPackage.Id, cancellationToken);
        return dto is null
            ? Result.Failure<MemberPackageDetailDto>(MemberPackageErrors.NotFound)
            : Result.Success(dto);
    }

    private async Task<Result> ApplyPendingCommercialUpdateAsync(
        MemberPackage memberPackage,
        UpdateMemberPackageCommand command,
        Guid? resolvedSalesUserId,
        bool hasUnsignedElectronicContract,
        CancellationToken cancellationToken)
    {
        var targetPackage = await packageRepository!.GetByIdAsync(command.NewPackageId ?? memberPackage.PackageId, cancellationToken);
        if (targetPackage is null || targetPackage.IsDeleted)
            return Result.Failure(PackageErrors.NotFound);

        var isPtTarget = targetPackage.TotalSessions is > 0;
        Guid? resolvedTrainerId = isPtTarget
            ? (command.TrainerId.HasValue ? (command.TrainerId.Value == Guid.Empty ? null : command.TrainerId.Value) : memberPackage.TrainerId)
            : null;

        Trainer? resolvedTrainer = null;
        if (resolvedTrainerId.HasValue && trainerRepository is not null)
        {
            resolvedTrainer = await trainerRepository.GetByIdAsync(resolvedTrainerId.Value, cancellationToken);
            if (resolvedTrainer is null)
                return Result.Failure(TrainerErrors.NotFound);
        }

        if (isPtTarget && !resolvedTrainerId.HasValue)
            return Result.Failure(MemberPackageErrors.TrainerRequired);

        memberPackage.RevisePendingCommercialTerms(
            targetPackage, resolvedTrainer, resolvedTrainerId,
            command.StartDate, command.DiscountPercent, command.DiscountAmount,
            command.BonusMonths, command.BonusDays, command.BonusSessions,
            command.ApplyVat, command.VatPercent, resolvedSalesUserId,
            command.ContractDate, command.CustomerSignedDate, hasUnsignedElectronicContract,
            command.CouponCode, command.PromotionName, command.Terms, command.Note);
        return Result.Success();
    }

    private static bool HasLockedContractFieldChanges(UpdateMemberPackageCommand command, MemberPackage memberPackage) =>
        (command.NewPackageId.HasValue && command.NewPackageId.Value != memberPackage.PackageId) ||
        (command.StartDate.HasValue && command.StartDate.Value != memberPackage.StartDate) ||
        (command.TrainerId.HasValue && command.TrainerId != memberPackage.TrainerId) ||
        (command.ContractDate.HasValue && command.ContractDate != memberPackage.ContractDate) ||
        (command.CustomerSignedDate.HasValue && command.CustomerSignedDate != memberPackage.CustomerSignedDate) ||
        (command.BonusMonths.HasValue && command.BonusMonths.Value != memberPackage.BonusMonths) ||
        (command.BonusDays.HasValue && command.BonusDays.Value != memberPackage.BonusDays) ||
        (command.BonusSessions.HasValue && command.BonusSessions.Value != memberPackage.BonusSessions) ||
        (command.DiscountPercent.HasValue && command.DiscountPercent.Value != memberPackage.DiscountPercent) ||
        (command.DiscountAmount.HasValue && command.DiscountAmount.Value != memberPackage.DiscountAmount) ||
        (command.ApplyVat.HasValue && command.ApplyVat.Value != memberPackage.ApplyVat) ||
        (command.VatPercent.HasValue && command.VatPercent.Value != memberPackage.VatPercent) ||
        (command.Terms is not null && !string.Equals(command.Terms.Trim(), memberPackage.Terms?.Trim(), StringComparison.Ordinal));
}
