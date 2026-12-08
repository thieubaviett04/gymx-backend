using GymX.Application.Common.Interfaces;
using GymX.Application.Common.Interfaces.Repositories;
using GymX.Application.Modules.Members.DTOs.Response;
using GymX.Domain.Common.Models;
using GymX.Domain.Constants;
using GymX.Domain.Constants.Members;
using GymX.Domain.Entities.Members;
using MediatR;

namespace GymX.Application.Modules.Members.Commands.ReinstateMemberPackage;

public class ReinstateMemberPackageCommandHandler(
    IMemberPackageRepository memberPackageRepository,
    IPackageRepository packageRepository,
    IGenericRepository<MemberPackageFreezeHistory> freezeHistoryRepository,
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
            return Result.Failure<MemberPackageDetailDto>(
                Error.NotFound("MemberPackage.NotFound", "Không tìm thấy gói tập của hội viên."));
        }

        if (memberPackage.Status != MemberPackageStatus.Suspended)
        {
            return Result.Failure<MemberPackageDetailDto>(
                Error.Conflict("MemberPackage.NotSuspended", "Gói tập không ở trạng thái bảo lưu."));
        }

        var vnToday = DateOnly.FromDateTime(DateTime.UtcNow.AddHours(7));
        var effectiveDate = command.ResumeDate ?? vnToday;
        var activeFreeze = (await freezeHistoryRepository.GetAllAsync(cancellationToken))
            .Where(f => f.MemberPackageId == memberPackage.Id && f.Status == FreezeTicketStatus.Active)
            .OrderByDescending(f => f.CreatedDate)
            .FirstOrDefault();

        if (activeFreeze is not null)
        {
            if (effectiveDate < activeFreeze.FreezeStartDate)
            {
                return Result.Failure<MemberPackageDetailDto>(
                    Error.Validation("MemberPackage.InvalidResumeDate", "Ngày mở bảo lưu không được trước ngày bắt đầu bảo lưu."));
            }
            if (effectiveDate > activeFreeze.ResumeDate)
            {
                return Result.Failure<MemberPackageDetailDto>(
                    Error.Validation("MemberPackage.InvalidResumeDate", "Ngày mở bảo lưu không được vượt quá ngày tập lại dự kiến."));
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
