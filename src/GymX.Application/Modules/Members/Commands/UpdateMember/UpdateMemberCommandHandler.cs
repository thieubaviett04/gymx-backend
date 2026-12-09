using GymX.Application.Common.Interfaces;
using GymX.Application.Common.Interfaces.Repositories;
using GymX.Application.Modules.Members.DTOs.Response;
using GymX.Domain.Common.Models;
using MediatR;

namespace GymX.Application.Modules.Members.Commands.UpdateMember;

public class UpdateMemberCommandHandler(
    IMemberRepository memberRepository,
    IUserRepository userRepository,
    INotificationService notificationService,
    IUnitOfWork unitOfWork)
    : IRequestHandler<UpdateMemberCommand, Result<MemberDetailDto>>
{
    public async Task<Result<MemberDetailDto>> Handle(
        UpdateMemberCommand command,
        CancellationToken cancellationToken)
    {
        var member = await memberRepository.GetByIdAsync(command.MemberId, cancellationToken);
        if (member is null)
        {
            return Result.Failure<MemberDetailDto>(
                Error.NotFound("Member.NotFound", "Không tìm thấy thông tin hội viên."));
        }

        var user = await userRepository.GetByIdAsync(member.UserId, cancellationToken);
        if (user is null)
        {
            return Result.Failure<MemberDetailDto>(
                Error.NotFound("User.NotFound", "Không tìm thấy tài khoản người dùng tương ứng."));
        }

        if (!string.IsNullOrWhiteSpace(command.PhoneNumber) && command.PhoneNumber != user.PhoneNumber)
        {
            var existingPhone = await userRepository.GetByPhoneNumberAsync(command.PhoneNumber, cancellationToken);
            if (existingPhone is not null && existingPhone.Id != user.Id)
            {
                return Result.Failure<MemberDetailDto>(
                    Error.Conflict("User.PhoneExists", "Số điện thoại này đã được sử dụng bởi tài khoản khác."));
            }
        }

        if (!string.IsNullOrWhiteSpace(command.Email) && command.Email != user.Email)
        {
            var existingEmail = await userRepository.GetByEmailAsync(command.Email, cancellationToken);
            if (existingEmail is not null && existingEmail.Id != user.Id)
            {
                return Result.Failure<MemberDetailDto>(
                    Error.Conflict("User.EmailExists", "Email này đã được sử dụng bởi tài khoản khác."));
            }
            user.UpdateEmail(command.Email);
        }

        user.UpdatePartialProfileInfo(
            command.FullName,
            command.PhoneNumber,
            command.Gender,
            command.DateOfBirth,
            command.Address);

        member.UpdatePartialProfile(
            command.EmergencyContactName,
            command.EmergencyContactPhone,
            command.HealthNote,
            command.NationalId,
            command.CustomerSource,
            command.AssignedEmployeeId,
            command.ReferredByMemberId,
            command.Province,
            command.Ward,
            command.EmergencyContactRelation);

        if (!string.IsNullOrWhiteSpace(command.MemberStatus))
        {
            member.ChangeStatus(command.MemberStatus);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        var detail = await memberRepository.GetMemberDetailByIdAsync(member.Id, cancellationToken);
        await notificationService.NotifyActivityAsync(
            "Cập nhật hồ sơ hội viên",
            $"Đã cập nhật thông tin hội viên {detail?.FullName ?? user.FullName} ({member.MemberCode}).",
            GymX.Domain.Constants.NotificationType.System,
            cancellationToken: cancellationToken);

        return Result.Success(detail!);
    }
}
