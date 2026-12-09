using GymX.Application.Common.Interfaces;
using GymX.Application.Common.Interfaces.Repositories;
using GymX.Application.Modules.Contracts.DTOs.Response;
using GymX.Domain.Common.Models;
using GymX.Domain.Constants;
using GymX.Domain.Errors;
using MediatR;

namespace GymX.Application.Modules.Contracts.Commands.UpdateMemberPackage;

public sealed class UpdateMemberPackageCommandHandler(
    IMemberRepository memberRepository,
    IMemberPackageRepository memberPackageRepository,
    INotificationService notificationService,
    IUnitOfWork unitOfWork)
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
            command.CustomerSignedDate,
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

        await unitOfWork.SaveChangesAsync(cancellationToken);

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
}
