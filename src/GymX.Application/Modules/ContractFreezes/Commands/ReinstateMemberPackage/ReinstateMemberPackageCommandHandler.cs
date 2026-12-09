using GymX.Application.Common.Interfaces;
using GymX.Application.Common.Interfaces.Repositories;
using GymX.Application.Modules.Contracts.DTOs.Response;
using GymX.Domain.Common.Models;
using GymX.Domain.Constants;
using GymX.Domain.Constants.Contracts;
using GymX.Domain.Entities.Members;
using GymX.Domain.Errors;
using MediatR;

namespace GymX.Application.Modules.ContractFreezes.Commands.ReinstateMemberPackage;

public sealed class ReinstateMemberPackageCommandHandler(
    IMemberPackageRepository memberPackageRepository,
    IContractFreezeRepository contractFreezeRepository,
    IPackageRepository packageRepository,
    INotificationService notificationService,
    IUnitOfWork unitOfWork)
    : IRequestHandler<ReinstateMemberPackageCommand, Result<MemberPackageDetailDto>>
{
    public async Task<Result<MemberPackageDetailDto>> Handle(
        ReinstateMemberPackageCommand command,
        CancellationToken cancellationToken)
    {
        var memberPackage = await memberPackageRepository.GetByIdAndMemberIdAsync(
            command.PackageId, command.MemberId, cancellationToken);

        if (memberPackage is null)
        {
            return Result.Failure<MemberPackageDetailDto>(MemberPackageErrors.NotFound);
        }

        if (memberPackage.Status != MemberPackageStatus.Suspended)
        {
            return Result.Failure<MemberPackageDetailDto>(MemberPackageErrors.NotSuspended);
        }

        if (memberPackage.IsSuspendedForViolation())
        {
            return Result.Failure<MemberPackageDetailDto>(MemberPackageErrors.CannotReinstateViolationSuspended);
        }

        var vnToday = DateOnly.FromDateTime(DateTime.UtcNow.AddHours(7));
        var effectiveDate = command.ResumeDate ?? vnToday;
        var activeFreeze = await contractFreezeRepository.GetLatestActiveByPackageIdAsync(
            memberPackage.Id,
            cancellationToken);

        if (activeFreeze is not null)
        {
            if (effectiveDate < activeFreeze.FreezeStartDate)
            {
                return Result.Failure<MemberPackageDetailDto>(
                    Error.Validation(MemberPackageErrors.InvalidResumeDate.Code, "Ngày mở bảo lưu không được trước ngày bắt đầu bảo lưu."));
            }

            if (effectiveDate > activeFreeze.ResumeDate)
            {
                return Result.Failure<MemberPackageDetailDto>(
                    Error.Validation(MemberPackageErrors.InvalidResumeDate.Code, "Ngày mở bảo lưu không được vượt quá ngày tập lại dự kiến."));
            }

            var actualDays = Math.Max(0, effectiveDate.DayNumber - activeFreeze.FreezeStartDate.DayNumber);
            var deltaDays = actualDays - activeFreeze.AddedExtensionDays;
            memberPackage.Reinstate(0);
            memberPackage.AdjustDatesForFreeze(deltaDays);
            activeFreeze.Complete(effectiveDate);
        }
        else
        {
            var extensionDays = 0;
            if (memberPackage.SuspendedUntil.HasValue && memberPackage.SuspendedUntil.Value > effectiveDate)
            {
                extensionDays = memberPackage.SuspendedUntil.Value.DayNumber - effectiveDate.DayNumber;
            }
            memberPackage.Reinstate(Math.Max(0, extensionDays));
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        var package = await packageRepository.GetByIdAsync(memberPackage.PackageId, cancellationToken);

        var contractRef = string.IsNullOrWhiteSpace(memberPackage.ContractNumber) ? "bảo lưu" : memberPackage.ContractNumber;
        var packageSuffix = string.IsNullOrWhiteSpace(package?.Name) ? string.Empty : $" ({package.Name})";
        await notificationService.NotifyActivityAsync(
            "Mở lại hợp đồng bảo lưu",
            $"đã mở lại hợp đồng {contractRef}{packageSuffix}.",
            NotificationType.Document,
            cancellationToken: cancellationToken);

        var dto = await memberPackageRepository.GetMemberPackageDetailDtoAsync(memberPackage.Id, cancellationToken);
        return dto is null
            ? Result.Failure<MemberPackageDetailDto>(MemberPackageErrors.NotFound)
            : Result.Success(dto);
    }
}
