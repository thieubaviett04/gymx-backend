using GymX.Application.Common.Helpers;
using GymX.Application.Common.Interfaces;
using GymX.Application.Common.Interfaces.Repositories;
using GymX.Domain.Common.Models;
using GymX.Domain.Constants;
using GymX.Domain.Errors;
using MediatR;

namespace GymX.Application.Modules.Members.Commands.ChangeMemberStatus;

public sealed class ChangeMemberStatusCommandHandler(
    IMemberRepository memberRepository,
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

        var upper = command.Status.Trim().ToUpperInvariant();
        if (upper != MemberStatus.Active && upper != MemberStatus.Inactive && upper != MemberStatus.Suspended)
        {
            return Result.Failure<bool>(MemberErrors.InvalidStatus);
        }

        member.ChangeStatus(upper);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        await notificationService.NotifyActivityAsync(
            "Đổi trạng thái hội viên",
            $"đã chuyển trạng thái hội viên {member.MemberCode} sang {NotificationFormatter.Status(upper)}.",
            NotificationType.System,
            cancellationToken: cancellationToken);

        return Result.Success(true);
    }
}
