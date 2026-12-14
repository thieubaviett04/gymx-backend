using GymX.Application.Common.Helpers;
using GymX.Application.Common.Interfaces;
using GymX.Application.Common.Interfaces.ElectronicContracts;
using GymX.Application.Common.Interfaces.Repositories;
using GymX.Application.Modules.Contracts.DTOs.Response;
using GymX.Domain.Common.Models;
using GymX.Domain.Constants;
using GymX.Domain.Entities.Employees;
using GymX.Domain.Errors;
using MediatR;

namespace GymX.Application.Modules.Contracts.Commands.UpdateMemberPackage;

public sealed class UpdateMemberPackageCommandHandler(
    IMemberRepository memberRepository,
    IMemberPackageRepository memberPackageRepository,
    INotificationService notificationService,
    IUnitOfWork unitOfWork,
    IElectronicContractRepository? electronicContractRepository = null,
    IElectronicContractWorkflowService? electronicContractWorkflowService = null,
    IPackageRepository? packageRepository = null,
    ITrainerRepository? trainerRepository = null)
    : IRequestHandler<UpdateMemberPackageCommand, Result<MemberPackageDetailDto>>
{
    public async Task<Result<MemberPackageDetailDto>> Handle(
        UpdateMemberPackageCommand command,
        CancellationToken cancellationToken)
    {
        var member = await memberRepository.GetByIdAsync(command.MemberId, cancellationToken);
        if (member is null || member.IsDeleted)
        {
            return Result.Failure<MemberPackageDetailDto>(MemberErrors.NotFound);
        }

        var memberPackage = await memberPackageRepository.GetByIdAsync(command.PackageId, cancellationToken);
        if (memberPackage is null || memberPackage.MemberId != command.MemberId)
        {
            return Result.Failure<MemberPackageDetailDto>(MemberPackageErrors.NotFound);
        }

        var hasUnsignedElectronicContract = false;
        if (electronicContractRepository is not null)
        {
            var hasSignedElectronicContract = await electronicContractRepository.HasSignedRegistrationContractAsync(
                memberPackage.Id,
                cancellationToken);

            if (hasSignedElectronicContract && HasLockedContractFieldChanges(command, memberPackage))
            {
                return Result.Failure<MemberPackageDetailDto>(ElectronicContractErrors.ContractLockedAfterSigning);
            }

            if (!hasSignedElectronicContract)
            {
                hasUnsignedElectronicContract = await electronicContractRepository.HasUnsignedRegistrationContractAsync(
                    memberPackage.Id,
                    cancellationToken);
            }
        }

        var isPendingCommercialState =
            memberPackage.Status == MemberPackageStatus.PendingSignature ||
            memberPackage.Status == MemberPackageStatus.PendingPayment;

        if (command.NewPackageId.HasValue &&
            command.NewPackageId.Value != memberPackage.PackageId &&
            !isPendingCommercialState)
        {
            return Result.Failure<MemberPackageDetailDto>(MemberPackageErrors.CannotChangePackageAfterSigning);
        }

        if (isPendingCommercialState && packageRepository is not null)
        {
            var targetPackageId = command.NewPackageId ?? memberPackage.PackageId;
            var targetPackage = await packageRepository.GetByIdAsync(targetPackageId, cancellationToken);
            if (targetPackage is null || targetPackage.IsDeleted)
            {
                return Result.Failure<MemberPackageDetailDto>(PackageErrors.NotFound);
            }

            var isPtTarget = targetPackage.TotalSessions is > 0;
            Guid? resolvedTrainerId = isPtTarget
                ? (command.TrainerId.HasValue
                    ? (command.TrainerId.Value == Guid.Empty ? null : command.TrainerId.Value)
                    : memberPackage.TrainerId)
                : null;

            Trainer? resolvedTrainer = null;
            if (resolvedTrainerId.HasValue && trainerRepository is not null)
            {
                resolvedTrainer = await trainerRepository.GetByIdAsync(resolvedTrainerId.Value, cancellationToken);
                if (resolvedTrainer is null)
                {
                    return Result.Failure<MemberPackageDetailDto>(TrainerErrors.NotFound);
                }
            }

            if (isPtTarget && !resolvedTrainerId.HasValue)
            {
                return Result.Failure<MemberPackageDetailDto>(MemberPackageErrors.TrainerRequired);
            }

            var effectiveStartDate = command.StartDate ?? memberPackage.StartDate;
            var effectiveBonusMonths = isPtTarget ? 0 : Math.Max(0, command.BonusMonths ?? memberPackage.BonusMonths);
            var effectiveBonusDays = isPtTarget ? 0 : Math.Max(0, command.BonusDays ?? memberPackage.BonusDays);
            var effectiveBonusSessions = isPtTarget ? Math.Max(0, command.BonusSessions ?? memberPackage.BonusSessions) : 0;

            var durationDays = targetPackage.DurationDays > 0
                ? targetPackage.DurationDays
                : (targetPackage.DurationMonths > 0 ? targetPackage.DurationMonths * 30 : 30);
            var recalculatedEndDate = effectiveStartDate
                .AddMonths(effectiveBonusMonths)
                .AddDays(durationDays + effectiveBonusDays);

            var basePrice = isPtTarget && resolvedTrainer is not null && resolvedTrainer.PricePerSession > 0
                ? targetPackage.TotalSessions!.Value * resolvedTrainer.PricePerSession
                : targetPackage.Price;

            var effectiveDiscountPercent = Math.Clamp(command.DiscountPercent ?? memberPackage.DiscountPercent, 0m, 100m);
            var effectiveDiscountAmount = Math.Max(0m, command.DiscountAmount ?? memberPackage.DiscountAmount);
            var discountByPercent = Math.Round(basePrice * (effectiveDiscountPercent / 100m), 0);
            var effectivePrice = Math.Max(0m, basePrice - discountByPercent - effectiveDiscountAmount);

            var packageSessions = isPtTarget ? targetPackage.TotalSessions!.Value : 0;
            var combinedSessions = packageSessions + effectiveBonusSessions;
            int? recalculatedTotalSessions = combinedSessions > 0 ? combinedSessions : null;

            var effectiveApplyVat = command.ApplyVat ?? memberPackage.ApplyVat;
            var effectiveVatPercent = effectiveApplyVat
                ? (command.VatPercent ?? (memberPackage.VatPercent > 0m ? memberPackage.VatPercent : 10m))
                : 0m;
            var vatPricing = VatPricing.Calculate(effectivePrice, effectiveApplyVat, effectiveVatPercent, priceIncludesVat: false);

            memberPackage.UpdatePendingCommercialPackage(
                targetPackage.Id,
                resolvedTrainerId,
                effectivePrice,
                effectiveStartDate,
                recalculatedEndDate,
                recalculatedTotalSessions);

            memberPackage.UpdateAdministrativeDetails(
                command.SalesEmployeeId,
                command.SalesEmployeeId.HasValue,
                command.ContractDate,
                hasUnsignedElectronicContract ? null : command.CustomerSignedDate,
                effectiveBonusMonths,
                effectiveBonusDays,
                effectiveBonusSessions,
                command.Terms,
                command.Note);

            memberPackage.UpdatePendingPricing(
                effectiveDiscountPercent,
                effectiveDiscountAmount,
                command.CouponCode,
                command.PromotionName,
                effectiveApplyVat,
                effectiveVatPercent);

            memberPackage.SetPricingExtras(
                command.CouponCode ?? memberPackage.CouponCode,
                command.PromotionName ?? memberPackage.PromotionName,
                effectiveBonusSessions,
                effectiveApplyVat,
                effectiveVatPercent,
                vatPricing.VatAmount);
        }
        else
        {
            if (command.StartDate.HasValue)
            {
                memberPackage.RescheduleStartDate(command.StartDate.Value);
            }

            if (command.TrainerId.HasValue)
            {
                memberPackage.AssignTrainer(command.TrainerId.Value == Guid.Empty ? null : command.TrainerId);
            }

            memberPackage.UpdateAdministrativeDetails(
                command.SalesEmployeeId,
                command.SalesEmployeeId.HasValue,
                command.ContractDate,
                hasUnsignedElectronicContract ? null : command.CustomerSignedDate,
                command.BonusMonths,
                command.BonusDays,
                command.BonusSessions,
                command.Terms,
                command.Note);

            memberPackage.UpdatePendingPricing(
                command.DiscountPercent,
                command.DiscountAmount,
                command.CouponCode,
                command.PromotionName,
                command.ApplyVat,
                command.VatPercent);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        if (hasUnsignedElectronicContract && electronicContractWorkflowService is not null)
        {
            await electronicContractWorkflowService.RefreshPendingSnapshotAsync(memberPackage.Id, cancellationToken);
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

    private static bool HasLockedContractFieldChanges(
        UpdateMemberPackageCommand command,
        GymX.Domain.Entities.Members.MemberPackage memberPackage)
    {
        if (command.NewPackageId.HasValue && command.NewPackageId.Value != memberPackage.PackageId) return true;
        if (command.StartDate.HasValue && command.StartDate.Value != memberPackage.StartDate) return true;
        if (command.TrainerId.HasValue && command.TrainerId != memberPackage.TrainerId) return true;
        if (command.ContractDate.HasValue && command.ContractDate != memberPackage.ContractDate) return true;
        if (command.CustomerSignedDate.HasValue && command.CustomerSignedDate != memberPackage.CustomerSignedDate) return true;
        if (command.BonusMonths.HasValue && command.BonusMonths.Value != memberPackage.BonusMonths) return true;
        if (command.BonusDays.HasValue && command.BonusDays.Value != memberPackage.BonusDays) return true;
        if (command.BonusSessions.HasValue && command.BonusSessions.Value != memberPackage.BonusSessions) return true;
        if (command.DiscountPercent.HasValue && command.DiscountPercent.Value != memberPackage.DiscountPercent) return true;
        if (command.DiscountAmount.HasValue && command.DiscountAmount.Value != memberPackage.DiscountAmount) return true;
        if (command.ApplyVat.HasValue && command.ApplyVat.Value != memberPackage.ApplyVat) return true;
        if (command.VatPercent.HasValue && command.VatPercent.Value != memberPackage.VatPercent) return true;
        if (command.Terms is not null && !string.Equals(command.Terms.Trim(), memberPackage.Terms?.Trim(), StringComparison.Ordinal)) return true;
        return false;
    }
}
