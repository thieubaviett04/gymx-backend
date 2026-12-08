using GymX.Application.Common.Interfaces;
using GymX.Application.Common.Interfaces.Authencation;
using GymX.Application.Common.Interfaces.Repositories;
using GymX.Application.Common.Utilities;
using GymX.Application.Modules.Members.DTOs.Response;
using GymX.Domain.Common.Models;
using GymX.Domain.Constants;
using GymX.Domain.Entities.Identity;
using GymX.Domain.Entities.Members;
using MediatR;

namespace GymX.Application.Modules.Members.Commands.CreateMember;

public class CreateMemberCommandHandler(
    IMemberRepository memberRepository,
    IUserRepository userRepository,
    IRoleRepository roleRepository,
    IPasswordHasher passwordHasher,
    INotificationService notificationService,
    IUnitOfWork unitOfWork)
    : IRequestHandler<CreateMemberCommand, Result<MemberDetailDto>>
{
    public async Task<Result<MemberDetailDto>> Handle(
        CreateMemberCommand command,
        CancellationToken cancellationToken)
    {
        var existingEmail = !string.IsNullOrWhiteSpace(command.Email)
            ? await userRepository.GetByEmailAsync(command.Email, cancellationToken)
            : null;
        var existingPhone = await userRepository.GetByPhoneNumberAsync(command.PhoneNumber, cancellationToken);

        if (existingEmail is not null || existingPhone is not null)
        {
            var conflictError = existingEmail is not null
                ? Error.Conflict("User.EmailExists", "Email này đã được sử dụng trong hệ thống.")
                : Error.Conflict("User.PhoneExists", "Số điện thoại này đã được sử dụng trong hệ thống.");

            return Result.Failure<MemberDetailDto>(conflictError);
        }

        var rawPassword = PasswordGenerator.Generate(8);
        var passwordHash = passwordHasher.Hash(rawPassword);
        var memberCode = await memberRepository.GenerateNextMemberCodeAsync(cancellationToken);

        var user = User.CreateWithPassword(command.Email, command.FullName, passwordHash);
        user.VerifyEmail();
        user.UpdateProfile(command.PhoneNumber, command.Gender, command.DateOfBirth, command.Address);

        var memberRole = await roleRepository.GetByCodeAsync(RoleCode.Member, cancellationToken);
        if (memberRole is not null)
        {
            user.AssignRole(memberRole.Id);
        }
        await userRepository.AddAsync(user, cancellationToken);

        var member = Member.Create(
            user.Id,
            memberCode,
            DateOnly.FromDateTime(DateTime.UtcNow),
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

        await memberRepository.AddAsync(member, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        await notificationService.NotifyActivityAsync(
            "Hội viên mới",
            $"Đã tạo hồ sơ hội viên mới: {command.FullName} ({memberCode}).",
            NotificationType.System,
            cancellationToken: cancellationToken);

        var detail = await memberRepository.GetMemberDetailByIdAsync(member.Id, cancellationToken);
        return Result.Success(detail!);
    }
}
