using GymX.Application.Common.Helpers;
using GymX.Application.Common.Interfaces;
using GymX.Application.Common.Interfaces.Repositories;
using GymX.Domain.Common.Models;
using GymX.Domain.Constants;
using MediatR;

namespace GymX.Application.Modules.Members.Commands.ChangeMemberStatus;

public record ChangeMemberStatusCommand(Guid MemberId, string Status) : IRequest<Result<bool>>;

public class ChangeMemberStatusCommandHandler(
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
            return Result.Failure<bool>(Error.NotFound("Member.NotFound", "Không tìm thấy hội viên."));
        }

        var upper = command.Status.Trim().ToUpperInvariant();
        if (upper != MemberStatus.Active && upper != MemberStatus.Inactive && upper != MemberStatus.Suspended)
        {
            return Result.Failure<bool>(Error.Validation("Member.InvalidStatus", "Trạng thái hội viên không hợp lệ."));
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
