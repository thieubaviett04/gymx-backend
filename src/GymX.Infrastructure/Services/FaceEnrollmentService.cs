using GymX.Application.Common.Interfaces;
using GymX.Application.Common.Interfaces.Repositories;
using GymX.Domain.Common.Models;
using GymX.Domain.Constants.Identity;
using GymX.Domain.Entities.Identity;

namespace GymX.Infrastructure.Services;

public sealed class FaceEnrollmentService(
    IFaceDataRepository faceDataRepository,
    IFaceRecognitionService faceRecognitionService,
    IEmployeeRepository employeeRepository,
    IMemberRepository memberRepository,
    IUserRepository userRepository,
    IUnitOfWork unitOfWork) : IFaceEnrollmentService
{
    public string EncodeFaceTemplate(byte[] imageBytes) =>
        $"{FaceRecognitionDefaults.ImageTemplatePrefix}{Convert.ToBase64String(imageBytes)}";

    public async Task<Result<double>> CompareWithAutoRefreshAsync(
        string probeFaceToken,
        FaceData targetFaceData,
        CancellationToken cancellationToken = default)
    {
        Result<double>? compareResult = null;
        if (!string.IsNullOrWhiteSpace(targetFaceData.ExternalFaceId))
        {
            compareResult = await faceRecognitionService.CompareFacesAsync(
                probeFaceToken,
                targetFaceData.ExternalFaceId,
                cancellationToken);

            if (compareResult.IsSuccess || compareResult.Error.Code != "FaceRecognition.InvalidFaceToken")
                return compareResult;
        }

        if (!TryDecodeFaceTemplate(targetFaceData.FaceTemplate, out var storedBytes))
        {
            return compareResult ?? Result.Failure<double>(
                Error.Validation("FaceRecognition.InvalidFaceToken", "Face token đã hết hạn và chưa có ảnh dự phòng."));
        }

        var refreshDetect = await faceRecognitionService.DetectFaceAsync(
            storedBytes,
            cancellationToken,
            skipQualityChecks: true);

        if (refreshDetect.IsSuccess)
        {
            var freshToken = refreshDetect.Value;
            targetFaceData.RefreshExternalFaceToken(freshToken);
            faceDataRepository.Update(targetFaceData);
            await unitOfWork.SaveChangesAsync(cancellationToken);

            await faceRecognitionService.AddFaceToFaceSetAsync(freshToken, cancellationToken);

            return await faceRecognitionService.CompareFacesAsync(
                probeFaceToken,
                freshToken,
                cancellationToken);
        }

        return await faceRecognitionService.CompareFaceWithImageAsync(
            probeFaceToken,
            storedBytes,
            cancellationToken);
    }

    public async Task<Result> EnsureNoDuplicateFaceAsync(
        string newFaceToken,
        Guid currentUserId,
        CancellationToken cancellationToken = default)
    {
        var activeOtherFaces = await faceDataRepository.GetActiveExcludingUserAsync(currentUserId, cancellationToken);
        var otherActiveFaces = activeOtherFaces
            .Where(face => !string.IsNullOrWhiteSpace(face.ExternalFaceId) || TryDecodeFaceTemplate(face.FaceTemplate, out _))
            .ToList();

        if (otherActiveFaces.Count == 0)
            return Result.Success();

        var otherFaceByToken = otherActiveFaces
            .Where(face => !string.IsNullOrWhiteSpace(face.ExternalFaceId))
            .GroupBy(face => face.ExternalFaceId!)
            .ToDictionary(group => group.Key, group => group.First());

        var checkedTokens = new HashSet<string>();

        var searchResult = await faceRecognitionService.SearchFacesInFaceSetAsync(newFaceToken, 5, cancellationToken);
        if (searchResult.IsSuccess)
        {
            foreach (var match in searchResult.Value)
            {
                checkedTokens.Add(match.FaceToken);
                if (match.Confidence >= FaceRecognitionDefaults.DuplicateConfidenceThreshold
                    && otherFaceByToken.TryGetValue(match.FaceToken, out var matchedOtherFace))
                {
                    var ownerInfo = await ResolveConflictOwnerInfoAsync(matchedOtherFace.UserId, cancellationToken);
                    if (ownerInfo is not null)
                    {
                        return Result.Failure(Error.Conflict(
                            "FaceRecognition.FaceAlreadyEnrolledToAnother",
                            $"Khuôn mặt đã đăng ký cho {ownerInfo}."));
                    }
                }
            }
        }

        foreach (var otherFace in otherActiveFaces)
        {
            if (!string.IsNullOrWhiteSpace(otherFace.ExternalFaceId)
                && checkedTokens.Contains(otherFace.ExternalFaceId))
            {
                continue;
            }

            var compareResult = await CompareWithAutoRefreshAsync(newFaceToken, otherFace, cancellationToken);
            if (compareResult.IsSuccess && compareResult.Value >= FaceRecognitionDefaults.DuplicateConfidenceThreshold)
            {
                var ownerInfo = await ResolveConflictOwnerInfoAsync(otherFace.UserId, cancellationToken);
                if (ownerInfo is not null)
                {
                    return Result.Failure(Error.Conflict(
                        "FaceRecognition.FaceAlreadyEnrolledToAnother",
                        $"Khuôn mặt đã đăng ký cho {ownerInfo}."));
                }
            }
        }

        return Result.Success();
    }

    private async Task<string?> ResolveConflictOwnerInfoAsync(Guid userId, CancellationToken cancellationToken)
    {
        var conflictingUser = await userRepository.GetByIdAsync(userId, cancellationToken);
        if (conflictingUser is null || conflictingUser.IsDeleted)
            return null;

        var conflictingEmployee = await employeeRepository.GetByUserIdAsync(userId, cancellationToken);
        if (conflictingEmployee is not null && !conflictingEmployee.IsDeleted)
            return $"{conflictingEmployee.EmployeeCode} - {conflictingUser.FullName}";

        var conflictingMember = await memberRepository.GetByUserIdAsync(userId, cancellationToken);
        if (conflictingMember is not null && !conflictingMember.IsDeleted)
            return $"{conflictingMember.MemberCode} - {conflictingUser.FullName}";

        if (conflictingEmployee is not null || conflictingMember is not null)
            return null;

        return conflictingUser.FullName;
    }

    private static bool TryDecodeFaceTemplate(string? template, out byte[] imageBytes)
    {
        if (!string.IsNullOrWhiteSpace(template)
            && template.StartsWith(FaceRecognitionDefaults.ImageTemplatePrefix, StringComparison.Ordinal))
        {
            try
            {
                imageBytes = Convert.FromBase64String(template[FaceRecognitionDefaults.ImageTemplatePrefix.Length..]);
                return imageBytes.Length > 0;
            }
            catch (FormatException)
            {
            }
        }

        imageBytes = [];
        return false;
    }
}
