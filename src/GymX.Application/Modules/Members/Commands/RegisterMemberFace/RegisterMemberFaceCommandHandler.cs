using GymX.Application.Common.Helpers;
using GymX.Application.Common.Interfaces;
using GymX.Application.Common.Interfaces.Repositories;
using GymX.Application.Modules.Members.DTOs.Response;
using GymX.Domain.Common.Models;
using GymX.Domain.Errors;
using GymX.Domain.Entities.Identity;
using MediatR;

namespace GymX.Application.Modules.Members.Commands.RegisterMemberFace;

public class RegisterMemberFaceCommandHandler(
    IMemberRepository memberRepository,
    IEmployeeRepository employeeRepository,
    IUserRepository userRepository,
    IFaceDataRepository faceDataRepository,
    IFaceRecognitionService faceRecognitionService,
    ICurrentUserService currentUserService,
    INotificationService notificationService,
    IUnitOfWork unitOfWork)
    : IRequestHandler<RegisterMemberFaceCommand, Result<MemberFaceDetailDto>>
{
    public async Task<Result<MemberFaceDetailDto>> Handle(
        RegisterMemberFaceCommand command,
        CancellationToken cancellationToken)
    {
        var member = await memberRepository.GetByIdAsync(command.MemberId, cancellationToken);
        if (member is null || member.IsDeleted)
        {
            return Result.Failure<MemberFaceDetailDto>(Error.NotFound("Member.NotFound", "Không tìm thấy hội viên."));
        }

        var user = await userRepository.GetByIdAsync(member.UserId, cancellationToken);
        if (user is null)
        {
            return Result.Failure<MemberFaceDetailDto>(Error.NotFound("Member.NotFound", "Không tìm thấy tài khoản hội viên."));
        }

        var detectResult = await faceRecognitionService.DetectFaceAsync(command.ImageBytes, cancellationToken);
        if (detectResult.IsFailure)
        {
            return Result.Failure<MemberFaceDetailDto>(detectResult.Error);
        }

        var faceToken = detectResult.Value;

        var duplicateCheck = await FaceEnrollmentHelper.EnsureNoDuplicateFaceAsync(
            faceToken,
            member.UserId,
            faceDataRepository,
            faceRecognitionService,
            employeeRepository,
            memberRepository,
            userRepository,
            unitOfWork,
            cancellationToken);
        if (duplicateCheck.IsFailure)
        {
            return Result.Failure<MemberFaceDetailDto>(duplicateCheck.Error);
        }

        await faceRecognitionService.AddFaceToFaceSetAsync(faceToken, cancellationToken);

        Guid? enrolledBy = Guid.TryParse(currentUserService.UserId, out var adminId) ? adminId : null;
        var encodedTemplate = FaceEnrollmentHelper.EncodeFaceTemplate(command.ImageBytes);

        var faceData = await faceDataRepository.GetByUserIdAsync(member.UserId, cancellationToken);
        string? oldToken = faceData?.ExternalFaceId;
        if (faceData is not null)
        {
            faceData.Reenroll(faceToken, encodedTemplate, enrolledBy);
            faceDataRepository.Update(faceData);
        }
        else
        {
            faceData = FaceData.Create(member.UserId, faceToken, encodedTemplate, enrolledBy);
            await faceDataRepository.AddAsync(faceData, cancellationToken);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        if (!string.IsNullOrWhiteSpace(oldToken) && oldToken != faceToken)
        {
            await faceRecognitionService.RemoveFaceFromFaceSetAsync(oldToken, cancellationToken);
        }

        await notificationService.NotifyActivityAsync(
            "Đăng ký FaceID hội viên",
            $"Đã đăng ký khuôn mặt cho hội viên {user.FullName} ({member.MemberCode}).",
            GymX.Domain.Constants.NotificationType.System,
            cancellationToken: cancellationToken);

        var dto = await memberRepository.GetMemberFaceDetailAsync(member.Id, cancellationToken);
        return dto is null
            ? Result.Failure<MemberFaceDetailDto>(MemberErrors.NotFound)
            : Result.Success(dto);
    }
}
