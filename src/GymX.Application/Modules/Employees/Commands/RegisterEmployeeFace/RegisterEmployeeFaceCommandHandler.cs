using GymX.Application.Common.Interfaces;
using GymX.Application.Common.Interfaces.Repositories;
using GymX.Application.Modules.Employees.DTOs.Response;
using GymX.Domain.Common.Models;
using GymX.Domain.Entities.Identity;
using GymX.Domain.Errors;
using MediatR;

namespace GymX.Application.Modules.Employees.Commands.RegisterEmployeeFace;

public class RegisterEmployeeFaceCommandHandler(
    IEmployeeRepository employeeRepository,
    IMemberRepository memberRepository,
    IUserRepository userRepository,
    IFaceDataRepository faceDataRepository,
    IFaceRecognitionService faceRecognitionService,
    ICurrentUserService currentUserService,
    INotificationService notificationService,
    IUnitOfWork unitOfWork)
    : IRequestHandler<RegisterEmployeeFaceCommand, Result<EmployeeFaceDetailDto>>
{
    public async Task<Result<EmployeeFaceDetailDto>> Handle(
        RegisterEmployeeFaceCommand command,
        CancellationToken cancellationToken)
    {
        var employee = await employeeRepository.GetByIdAsync(command.EmployeeId, cancellationToken);
        if (employee is null || employee.IsDeleted)
        {
            return Result.Failure<EmployeeFaceDetailDto>(EmployeeFaceErrors.EmployeeNotFound);
        }

        var user = await userRepository.GetByIdAsync(employee.UserId, cancellationToken);
        if (user is null)
        {
            return Result.Failure<EmployeeFaceDetailDto>(EmployeeFaceErrors.EmployeeNotFound);
        }

        var detectResult = await faceRecognitionService.DetectFaceAsync(command.ImageBytes, cancellationToken);
        if (detectResult.IsFailure)
        {
            return Result.Failure<EmployeeFaceDetailDto>(detectResult.Error);
        }

        var faceToken = detectResult.Value;

        var otherActiveFaces = (await faceDataRepository.GetAllAsync(cancellationToken))
            .Where(f => f.Status == "ACTIVE" && f.UserId != employee.UserId && !string.IsNullOrWhiteSpace(f.ExternalFaceId))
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
                    return Result.Failure<EmployeeFaceDetailDto>(Error.Conflict(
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
                return Result.Failure<EmployeeFaceDetailDto>(Error.Conflict(
                    "FaceRecognition.FaceAlreadyEnrolledToAnother",
                    $"Khuôn mặt đã đăng ký cho {ownerInfo}."));
            }

            await Task.Delay(350, cancellationToken);
        }

        var addResult = await faceRecognitionService.AddFaceToFaceSetAsync(faceToken, cancellationToken);
        if (addResult.IsFailure)
        {
            return Result.Failure<EmployeeFaceDetailDto>(addResult.Error);
        }

        Guid? enrolledBy = Guid.TryParse(currentUserService.UserId, out var adminId) ? adminId : null;

        var faceData = await faceDataRepository.GetByUserIdAsync(employee.UserId, cancellationToken);
        string? oldToken = faceData?.ExternalFaceId;
        if (faceData is not null)
        {
            faceData.Reenroll(faceToken, faceToken, enrolledBy);
            faceDataRepository.Update(faceData);
        }
        else
        {
            faceData = FaceData.Create(employee.UserId, faceToken, faceToken, enrolledBy);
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

        var dto = new EmployeeFaceDetailDto
        {
            EmployeeId = employee.Id,
            UserId = employee.UserId,
            EmployeeCode = employee.EmployeeCode,
            FullName = user.FullName,
            Position = employee.Position,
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
            "Đăng ký FaceID nhân viên",
            $"Đã đăng ký khuôn mặt cho nhân viên {user.FullName} ({employee.EmployeeCode}).",
            GymX.Domain.Constants.NotificationType.System,
            cancellationToken: cancellationToken);

        return Result.Success(dto);
    }

    private async Task<string> ResolveConflictOwnerInfoAsync(Guid userId, CancellationToken cancellationToken)
    {
        var conflictingEmployee = await employeeRepository.GetByUserIdAsync(userId, cancellationToken);
        var conflictingMember = await memberRepository.GetByUserIdAsync(userId, cancellationToken);
        var conflictingUser = await userRepository.GetByIdAsync(userId, cancellationToken);

        return conflictingEmployee is not null
            ? $"{conflictingEmployee.EmployeeCode} - {conflictingUser?.FullName ?? ""}"
            : conflictingMember is not null
                ? $"{conflictingMember.MemberCode} - {conflictingUser?.FullName ?? ""}"
                : conflictingUser?.FullName ?? "khác";
    }
}
