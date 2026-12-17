using GymX.Application.Common.Interfaces;
using GymX.Application.Common.Interfaces.Repositories;
using GymX.Application.Modules.Contracts.DTOs.Response;
using GymX.Domain.Common.Models;
using GymX.Domain.Constants;
using GymX.Domain.Errors;
using MediatR;

namespace GymX.Application.Modules.Contracts.Commands.ActivateMemberPackage;

public sealed class ActivateMemberPackageCommandHandler(
    IMemberPackageRepository memberPackageRepository,
    IPackageRepository packageRepository,
    IDateTimeProvider dateTimeProvider,
    INotificationService notificationService,
    IUnitOfWork unitOfWork,
    IElectronicContractRepository? electronicContractRepository = null)
    : IRequestHandler<ActivateMemberPackageCommand, Result<MemberPackageDetailDto>>
{
    public async Task<Result<MemberPackageDetailDto>> Handle(
        ActivateMemberPackageCommand command,
        CancellationToken cancellationToken)
    {
        var memberPackage = await memberPackageRepository.GetByIdAndMemberIdAsync(
            command.PackageId, command.MemberId, cancellationToken);

        if (memberPackage is null)
        {
            return Result.Failure<MemberPackageDetailDto>(MemberPackageErrors.NotFound);
        }

        if (memberPackage.Status == MemberPackageStatus.PendingSignature ||
            memberPackage.Status == MemberPackageStatus.PendingPayment)
        {
            return Result.Failure<MemberPackageDetailDto>(MemberPackageErrors.CannotActivateUnpaid);
        }

        if (memberPackage.Status != MemberPackageStatus.Pending &&
            memberPackage.Status != MemberPackageStatus.Active)
        {
            return Result.Failure<MemberPackageDetailDto>(MemberPackageErrors.InvalidStatus);
        }

        if (electronicContractRepository is not null)
        {
            var hasUnsignedContract = await electronicContractRepository.HasUnsignedRegistrationContractAsync(
                memberPackage.Id,
                cancellationToken);
            if (hasUnsignedContract)
            {
                return Result.Failure<MemberPackageDetailDto>(MemberPackageErrors.CannotActivateUnpaid);
            }
        }

        var today = DateOnly.FromDateTime(dateTimeProvider.UtcNow.AddHours(7));
        var activationDate = command.ActivationDate ?? today;

        if (activationDate < today)
        {
            return Result.Failure<MemberPackageDetailDto>(
                Error.Validation(MemberPackageErrors.InvalidActivationDate.Code, "Ngày kích hoạt không được trước ngày hôm nay."));
        }

        if (memberPackage.StartDate >= today && activationDate > memberPackage.StartDate)
        {
            return Result.Failure<MemberPackageDetailDto>(
                Error.Validation(MemberPackageErrors.InvalidActivationDate.Code, "Ngày kích hoạt không được vượt quá ngày bắt đầu hợp đồng."));
        }

        if (command.ActivationDate.HasValue || memberPackage.StartDate > today)
        {
            memberPackage.ActivateAt(activationDate);
        }
        else
        {
            memberPackage.Activate();
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        var package = await packageRepository.GetByIdAsync(memberPackage.PackageId, cancellationToken);

        var contractRef = string.IsNullOrWhiteSpace(memberPackage.ContractNumber) ? "hội viên" : memberPackage.ContractNumber;
        var packageSuffix = string.IsNullOrWhiteSpace(package?.Name) ? string.Empty : $" ({package.Name})";
        await notificationService.NotifyActivityAsync(
            "Kích hoạt hợp đồng gói tập",
            $"đã kích hoạt hợp đồng {contractRef}{packageSuffix}.",
            NotificationType.Document,
            cancellationToken: cancellationToken);

        var dto = await memberPackageRepository.GetMemberPackageDetailDtoAsync(memberPackage.Id, cancellationToken);
        return dto is null
            ? Result.Failure<MemberPackageDetailDto>(MemberPackageErrors.NotFound)
            : Result.Success(dto);
    }
}
