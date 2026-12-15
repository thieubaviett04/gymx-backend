using GymX.Application.Common.Interfaces;
using GymX.Application.Common.Interfaces.Repositories;
using GymX.Application.Modules.Members.DTOs.Response;
using GymX.Domain.Common.Models;
using GymX.Domain.Constants;
using GymX.Domain.Entities.Identity;
using GymX.Domain.Errors;
using MediatR;

namespace GymX.Application.Modules.Members.Commands.RegisterMemberFace;

public class RegisterMemberFaceCommandHandler(
    IMemberRepository memberRepository,
    IUserRepository userRepository,
    IFaceDataRepository faceDataRepository,
    IFaceRecognitionService faceRecognitionService,
    IFaceEnrollmentService faceEnrollmentService,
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
            return Result.Failure<MemberFaceDetailDto>(MemberErrors.NotFound);

        var user = await userRepository.GetByIdAsync(member.UserId, cancellationToken);
        if (user is null)
            return Result.Failure<MemberFaceDetailDto>(MemberErrors.NotFound);

        var detectResult = await faceRecognitionService.DetectFaceAsync(command.ImageBytes, cancellationToken);
        if (detectResult.IsFailure)
            return Result.Failure<MemberFaceDetailDto>(detectResult.Error);

        var faceToken = detectResult.Value;
        var duplicateCheck = await faceEnrollmentService.EnsureNoDuplicateFaceAsync(faceToken, member.UserId, cancellationToken);
        if (duplicateCheck.IsFailure)
            return Result.Failure<MemberFaceDetailDto>(duplicateCheck.Error);

        await faceRecognitionService.AddFaceToFaceSetAsync(faceToken, cancellationToken);

        Guid? enrolledBy = Guid.TryParse(currentUserService.UserId, out var adminId) ? adminId : null;
        var encodedTemplate = faceEnrollmentService.EncodeFaceTemplate(command.ImageBytes);

        var faceData = await faceDataRepository.GetByUserIdAsync(member.UserId, cancellationToken);
        var oldToken = faceData?.ExternalFaceId;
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
            await faceRecognitionService.RemoveFaceFromFaceSetAsync(oldToken, cancellationToken);

        await notificationService.NotifyActivityAsync(
            "Đăng ký FaceID hội viên",
            $"Đã đăng ký khuôn mặt cho hội viên {user.FullName} ({member.MemberCode}).",
            NotificationType.System,
            cancellationToken: cancellationToken);

        var dto = await memberRepository.GetMemberFaceDetailAsync(member.Id, cancellationToken);
        return dto is null
            ? Result.Failure<MemberFaceDetailDto>(MemberErrors.NotFound)
            : Result.Success(dto);
    }
}
