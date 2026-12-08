using GymX.Application.Common.Interfaces;
using GymX.Application.Common.Interfaces.Repositories;
using GymX.Application.Modules.Members.DTOs.Response;
using GymX.Domain.Common.Models;
using GymX.Domain.Constants;
using MediatR;

namespace GymX.Application.Modules.Members.Commands.ActivateMemberPackage;

public class ActivateMemberPackageCommandHandler(
    IMemberPackageRepository memberPackageRepository,
    IPackageRepository packageRepository,
    IDateTimeProvider dateTimeProvider,
    INotificationService notificationService,
    IUnitOfWork unitOfWork)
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
            return Result.Failure<MemberPackageDetailDto>(
                Error.NotFound("MemberPackage.NotFound", "Không tìm thấy thông tin gói tập của hội viên"));
        }

        var today = DateOnly.FromDateTime(dateTimeProvider.UtcNow.AddHours(7));
        var activationDate = command.ActivationDate ?? today;

        if (activationDate < today)
        {
            return Result.Failure<MemberPackageDetailDto>(
                Error.Validation("MemberPackage.InvalidActivationDate", "Ngày kích hoạt không được trước ngày hôm nay."));
        }

        if (memberPackage.StartDate >= today && activationDate > memberPackage.StartDate)
        {
            return Result.Failure<MemberPackageDetailDto>(
                Error.Validation("MemberPackage.InvalidActivationDate", "Ngày kích hoạt không được vượt quá ngày bắt đầu hợp đồng."));
        }

        if (command.ActivationDate.HasValue || memberPackage.StartDate > today)
        {
            var durationDays = Math.Max(1, memberPackage.EndDate.DayNumber - memberPackage.StartDate.DayNumber);
            typeof(GymX.Domain.Entities.Members.MemberPackage)
                .GetProperty("StartDate")?
                .SetValue(memberPackage, activationDate);
            typeof(GymX.Domain.Entities.Members.MemberPackage)
                .GetProperty("EndDate")?
                .SetValue(memberPackage, activationDate.AddDays(durationDays));
        }

        memberPackage.Activate();
        await unitOfWork.SaveChangesAsync(cancellationToken);

        var package = await packageRepository.GetByIdAsync(memberPackage.PackageId, cancellationToken);

        var contractRef = string.IsNullOrWhiteSpace(memberPackage.ContractNumber) ? "hội viên" : memberPackage.ContractNumber;
        var packageSuffix = string.IsNullOrWhiteSpace(package?.Name) ? string.Empty : $" ({package.Name})";
        await notificationService.NotifyActivityAsync(
            "Kích hoạt hợp đồng gói tập",
            $"đã kích hoạt hợp đồng {contractRef}{packageSuffix}.",
            NotificationType.Document,
            cancellationToken: cancellationToken);

        return Result.Success(new MemberPackageDetailDto
        {
            Id = memberPackage.Id,
            PackageId = memberPackage.PackageId,
            PackageName = package?.Name ?? string.Empty,
            PackageCode = package?.PackageCode ?? string.Empty,
            Status = memberPackage.Status,
            StartDate = memberPackage.StartDate.ToString("yyyy-MM-dd"),
            EndDate = memberPackage.EndDate.ToString("yyyy-MM-dd"),
            TotalSessions = memberPackage.TotalSessions,
            UsedSessions = memberPackage.UsedSessions,
            RemainingSessions = memberPackage.RemainingCheckins,
            Price = memberPackage.PriceAtPurchase,
            CreatedDate = memberPackage.CreatedDate
        });
    }
}
