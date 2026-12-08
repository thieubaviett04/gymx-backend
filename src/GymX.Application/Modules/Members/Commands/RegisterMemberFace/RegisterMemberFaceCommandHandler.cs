using GymX.Application.Common.Interfaces;
using GymX.Application.Common.Interfaces.Repositories;
using GymX.Application.Modules.Members.DTOs.Response;
using GymX.Domain.Common.Models;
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

        var otherActiveFaces = (await faceDataRepository.GetAllAsync(cancellationToken))
            .Where(f => f.Status == "ACTIVE" && f.UserId != member.UserId && !string.IsNullOrWhiteSpace(f.ExternalFaceId))
            .ToList();

        var otherFaceByToken = otherActiveFaces
            .GroupBy(f => f.ExternalFaceId!)
            .ToDictionary(g => g.Key, g => g.First());

        var checkedTokens = new HashSet<string>();

        var searchResult = await faceRecognitionService.SearchFacesInFaceSetAsync(faceToken, 5, cancellationToken);
        if (searchResult.IsSuccess)
        {
            foreach (var match in searchResult.Value)
            {
                checkedTokens.Add(match.FaceToken);
                if (match.Confidence >= 75.0 && otherFaceByToken.TryGetValue(match.FaceToken, out var matchedOtherFace))
                {
                    var ownerInfo = await ResolveConflictOwnerInfoAsync(matchedOtherFace.UserId, cancellationToken);
                    return Result.Failure<MemberFaceDetailDto>(Error.Conflict(
                        "FaceRecognition.FaceAlreadyEnrolledToAnother",
                        $"Khuôn mặt đã đăng ký cho {ownerInfo}."));
                }
            }
        }

        foreach (var otherFace in otherActiveFaces)
        {
            if (checkedTokens.Contains(otherFace.ExternalFaceId!))
            {
                continue;
            }

            var compareResult = await faceRecognitionService.CompareFacesAsync(faceToken, otherFace.ExternalFaceId!, cancellationToken);
            if (compareResult.IsSuccess && compareResult.Value >= 75.0)
            {
                var ownerInfo = await ResolveConflictOwnerInfoAsync(otherFace.UserId, cancellationToken);
                return Result.Failure<MemberFaceDetailDto>(Error.Conflict(
                    "FaceRecognition.FaceAlreadyEnrolledToAnother",
                    $"Khuôn mặt đã đăng ký cho {ownerInfo}."));
            }

            await Task.Delay(350, cancellationToken);
        }

        var addResult = await faceRecognitionService.AddFaceToFaceSetAsync(faceToken, cancellationToken);
        if (addResult.IsFailure)
        {
            return Result.Failure<MemberFaceDetailDto>(addResult.Error);
        }

        Guid? enrolledBy = Guid.TryParse(currentUserService.UserId, out var adminId) ? adminId : null;

        var faceData = await faceDataRepository.GetByUserIdAsync(member.UserId, cancellationToken);
        string? oldToken = faceData?.ExternalFaceId;
        if (faceData is not null)
        {
            faceData.Reenroll(faceToken, faceToken, enrolledBy);
            faceDataRepository.Update(faceData);
        }
        else
        {
            faceData = FaceData.Create(member.UserId, faceToken, faceToken, enrolledBy);
            await faceDataRepository.AddAsync(faceData, cancellationToken);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        if (!string.IsNullOrWhiteSpace(oldToken) && oldToken != faceToken)
        {
            await faceRecognitionService.RemoveFaceFromFaceSetAsync(oldToken, cancellationToken);
        }

        string? enrolledByName = null;
        if (enrolledBy is Guid enrolledById)
        {
            var enrolledByUser = await userRepository.GetByIdAsync(enrolledById, cancellationToken);
            enrolledByName = enrolledByUser?.FullName;
        }

        var dto = new MemberFaceDetailDto
        {
            MemberId = member.Id,
            UserId = member.UserId,
            MemberCode = member.MemberCode,
            FullName = user.FullName,
            HasFaceEnrolled = true,
            Status = faceData.Status,
            Provider = faceData.Provider,
            ExternalFaceId = faceData.ExternalFaceId,
            EnrolledAt = faceData.EnrolledAt,
            EnrolledBy = faceData.EnrolledBy,
            EnrolledByName = enrolledByName,
            UpdatedAt = faceData.LastModifiedDate ?? faceData.EnrolledAt
        };

        await notificationService.NotifyActivityAsync(
            "Đăng ký FaceID hội viên",
            $"Đã đăng ký khuôn mặt cho hội viên {user.FullName} ({member.MemberCode}).",
            GymX.Domain.Constants.NotificationType.System,
            cancellationToken: cancellationToken);

        return Result.Success(dto);
    }

    private async Task<string> ResolveConflictOwnerInfoAsync(Guid userId, CancellationToken cancellationToken)
    {
        var conflictingMember = await memberRepository.GetByUserIdAsync(userId, cancellationToken);
        var conflictingEmployee = await employeeRepository.GetByUserIdAsync(userId, cancellationToken);
        var conflictingUser = await userRepository.GetByIdAsync(userId, cancellationToken);

        return conflictingMember is not null
            ? $"{conflictingMember.MemberCode} - {conflictingUser?.FullName ?? ""}"
            : conflictingEmployee is not null
                ? $"{conflictingEmployee.EmployeeCode} - {conflictingUser?.FullName ?? ""}"
                : conflictingUser?.FullName ?? "khác";
    }
}
