using GymX.Application.Common.Interfaces;
using GymX.Application.Common.Interfaces.Repositories;
using GymX.Domain.Common.Models;
using MediatR;

namespace GymX.Application.Modules.Members.Commands.DeleteMember;

public class DeleteMemberCommandHandler(
    IMemberRepository memberRepository,
    IUserRepository userRepository,
    INotificationService notificationService,
    IUnitOfWork unitOfWork)
    : IRequestHandler<DeleteMemberCommand, Result>
{
    public async Task<Result> Handle(
        DeleteMemberCommand command,
        CancellationToken cancellationToken)
    {
        var member = await memberRepository.GetByIdAsync(command.MemberId, cancellationToken);
        if (member is null)
        {
            return Result.Failure(Error.NotFound("Member.NotFound", "Không tìm thấy hội viên."));
        }

        var hasActivePackage = await memberRepository.HasActiveMemberPackageAsync(member.Id, cancellationToken);
        if (hasActivePackage)
        {
            return Result.Failure(Error.Conflict(
                "Member.HasActivePackage",
                "Không thể xóa hội viên đang có gói tập đang hiệu lực hoặc đang bảo lưu."));
        }

        member.Deactivate();
        memberRepository.Delete(member);

        var user = await userRepository.GetByIdAsync(member.UserId, cancellationToken);
        if (user is not null)
        {
            user.Deactivate();
            userRepository.Delete(user);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        await notificationService.NotifyActivityAsync(
            "Xóa hồ sơ hội viên",
            $"Đã xóa hội viên {member.MemberCode} ({user?.FullName ?? string.Empty}).",
            GymX.Domain.Constants.NotificationType.System,
            cancellationToken: cancellationToken);

        return Result.Success();
    }
}
