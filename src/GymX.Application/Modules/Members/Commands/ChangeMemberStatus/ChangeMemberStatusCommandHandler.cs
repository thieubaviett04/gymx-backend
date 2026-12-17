using GymX.Application.Common.Utilities;
using GymX.Application.Common.Interfaces;
using GymX.Application.Common.Interfaces.Repositories;
using GymX.Domain.Common.Models;
using GymX.Domain.Constants;
using GymX.Domain.Errors;
using MediatR;

namespace GymX.Application.Modules.Members.Commands.ChangeMemberStatus;

public sealed class ChangeMemberStatusCommandHandler(
    IMemberRepository memberRepository,
    IMemberViolationEnforcementService violationEnforcementService,
    INotificationService notificationService,
    IUnitOfWork unitOfWork)
    : IRequestHandler<ChangeMemberStatusCommand, Result<bool>>
{
    public async Task<Result<bool>> Handle(ChangeMemberStatusCommand command, CancellationToken cancellationToken)
    {
        var member = await memberRepository.GetByIdAsync(command.MemberId, cancellationToken);
        if (member is null || member.IsDeleted)
        {
            return Result.Failure<bool>(MemberErrors.NotFound);
        }

        var normalizedStatus = command.Status.Trim().ToUpperInvariant();
        if (normalizedStatus != MemberStatus.Active &&
            normalizedStatus != MemberStatus.Inactive &&
            normalizedStatus != MemberStatus.Suspended)
        {
            return Result.Failure<bool>(MemberErrors.InvalidStatus);
        }

        if (normalizedStatus == MemberStatus.Active &&
            member.MemberStatus == MemberStatus.Suspended &&
            command.EffectiveDate.HasValue)
        {
            var todayVn = DateOnly.FromDateTime(DateTime.UtcNow.AddHours(7));
            var (fromDate, untilDate) = await violationEnforcementService.GetViolationSuspensionWindowAsync(
                member.Id,
                cancellationToken);

            if (fromDate.HasValue && command.EffectiveDate.Value < fromDate.Value)
            {
                return Result.Failure<bool>(MemberErrors.UnlockDateBeforeSuspendedStart);
            }

            if (untilDate.HasValue && command.EffectiveDate.Value > untilDate.Value)
            {
                return Result.Failure<bool>(MemberErrors.UnlockDateExceedsSuspendedUntil);
            }

            if (command.EffectiveDate.Value > todayVn)
            {
                await violationEnforcementService.RescheduleViolationSuspensionUntilAsync(
                    member.Id,
                    command.EffectiveDate.Value,
                    cancellationToken);

                await unitOfWork.SaveChangesAsync(cancellationToken);

                await notificationService.NotifyActivityAsync(
                    "Cập nhật ngày mở khóa hội viên",
                    $"đã hẹn ngày mở khóa tài khoản hội viên {member.MemberCode} vào {command.EffectiveDate.Value:dd/MM/yyyy}.",
                    NotificationType.System,
                    cancellationToken: cancellationToken);

                return Result.Success(true);
            }
        }

        var wasSuspended = member.MemberStatus == MemberStatus.Suspended;
        member.ChangeStatus(normalizedStatus);
        memberRepository.Update(member);

        if (normalizedStatus == MemberStatus.Active)
        {
            await violationEnforcementService.RestoreMemberAccountAndContractsAsync(member, cancellationToken);
        }
        else if (normalizedStatus == MemberStatus.Inactive)
        {
            await violationEnforcementService.LockUserAccountAsync(member.UserId, cancellationToken);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        var notifyTitle = wasSuspended && normalizedStatus == MemberStatus.Active
            ? "Mở khóa tài khoản hội viên"
            : "Đổi trạng thái hội viên";
        var notifyDesc = wasSuspended && normalizedStatus == MemberStatus.Active
            ? $"đã mở khóa tài khoản và khôi phục các gói tập cho hội viên {member.MemberCode}."
            : $"đã chuyển trạng thái hội viên {member.MemberCode} sang {NotificationFormatter.Status(normalizedStatus)}.";

        await notificationService.NotifyActivityAsync(
            notifyTitle,
            notifyDesc,
            NotificationType.System,
            cancellationToken: cancellationToken);

        return Result.Success(true);
    }
}
