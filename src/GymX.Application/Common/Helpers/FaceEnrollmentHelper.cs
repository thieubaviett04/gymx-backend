using GymX.Application.Common.Interfaces;
using GymX.Application.Common.Interfaces.Repositories;
using GymX.Domain.Common.Models;
using GymX.Domain.Constants.Identity;
using GymX.Domain.Entities.Identity;

namespace GymX.Application.Common.Helpers;

internal static class FaceEnrollmentHelper
{
    public const string ImageTemplatePrefix = "IMG_B64:";
    public const double DuplicateConfidenceThreshold = 75.0;
    public const double HighConfidenceShortCircuitThreshold = 85.0;

    public static string EncodeFaceTemplate(byte[] imageBytes)
        => $"{ImageTemplatePrefix}{Convert.ToBase64String(imageBytes)}";

    public static bool TryDecodeFaceTemplate(string? template, out byte[] imageBytes)
    {
        if (!string.IsNullOrWhiteSpace(template)
            && template.StartsWith(ImageTemplatePrefix, StringComparison.Ordinal))
        {
            try
            {
                imageBytes = Convert.FromBase64String(template[ImageTemplatePrefix.Length..]);
                return imageBytes.Length > 0;
            }
            catch (FormatException)
            {
                // Legacy or malformed template
            }
        }

        imageBytes = Array.Empty<byte>();
        return false;
    }

    /// <summary>
    /// Compares <paramref name="probeFaceToken"/> against <paramref name="targetFaceData"/>.
    /// When the stored Face++ token has expired (>72h, InvalidFaceToken), automatically
    /// re-detects the persisted image in <see cref="FaceData.FaceTemplate"/> to refresh
    /// <see cref="FaceData.ExternalFaceId"/> for the next 72 hours, or falls back to direct image comparison.
    /// </summary>
    public static async Task<Result<double>> CompareWithAutoRefreshAsync(
        string probeFaceToken,
        FaceData targetFaceData,
        IFaceRecognitionService faceRecognitionService,
        IFaceDataRepository faceDataRepository,
        IUnitOfWork unitOfWork,
        CancellationToken cancellationToken)
    {
        Result<double>? compareResult = null;
        if (!string.IsNullOrWhiteSpace(targetFaceData.ExternalFaceId))
        {
            compareResult = await faceRecognitionService.CompareFacesAsync(
                probeFaceToken,
                targetFaceData.ExternalFaceId,
                cancellationToken);

            if (compareResult.IsSuccess || compareResult.Error.Code != "FaceRecognition.InvalidFaceToken")
            {
                return compareResult;
            }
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

    public static async Task<Result> EnsureNoDuplicateFaceAsync(
        string newFaceToken,
        Guid currentUserId,
        IFaceDataRepository faceDataRepository,
        IFaceRecognitionService faceRecognitionService,
        IEmployeeRepository employeeRepository,
        IMemberRepository memberRepository,
        IUserRepository userRepository,
        IUnitOfWork unitOfWork,
        CancellationToken cancellationToken)
    {
        var otherActiveFaces = (await faceDataRepository.GetAllAsync(cancellationToken))
            .Where(f => f.Status == FaceDataStatus.Active
                        && f.UserId != currentUserId
                        && (!string.IsNullOrWhiteSpace(f.ExternalFaceId) || TryDecodeFaceTemplate(f.FaceTemplate, out _)))
            .ToList();

        if (otherActiveFaces.Count == 0)
        {
            return Result.Success();
        }

        var otherFaceByToken = otherActiveFaces
            .Where(f => !string.IsNullOrWhiteSpace(f.ExternalFaceId))
            .GroupBy(f => f.ExternalFaceId!)
            .ToDictionary(g => g.Key, g => g.First());

        var checkedTokens = new HashSet<string>();

        var searchResult = await faceRecognitionService.SearchFacesInFaceSetAsync(newFaceToken, 5, cancellationToken);
        if (searchResult.IsSuccess)
        {
            foreach (var match in searchResult.Value)
            {
                checkedTokens.Add(match.FaceToken);
                if (match.Confidence >= DuplicateConfidenceThreshold
                    && otherFaceByToken.TryGetValue(match.FaceToken, out var matchedOtherFace))
                {
                    var ownerInfo = await ResolveConflictOwnerInfoAsync(
                        matchedOtherFace.UserId,
                        employeeRepository,
                        memberRepository,
                        userRepository,
                        cancellationToken);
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

            var compareResult = await CompareWithAutoRefreshAsync(
                newFaceToken,
                otherFace,
                faceRecognitionService,
                faceDataRepository,
                unitOfWork,
                cancellationToken);

            if (compareResult.IsSuccess && compareResult.Value >= DuplicateConfidenceThreshold)
            {
                var ownerInfo = await ResolveConflictOwnerInfoAsync(
                    otherFace.UserId,
                    employeeRepository,
                    memberRepository,
                    userRepository,
                    cancellationToken);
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

    private static async Task<string?> ResolveConflictOwnerInfoAsync(
        Guid userId,
        IEmployeeRepository employeeRepository,
        IMemberRepository memberRepository,
        IUserRepository userRepository,
        CancellationToken cancellationToken)
    {
        var conflictingUser = await userRepository.GetByIdAsync(userId, cancellationToken);
        if (conflictingUser is null || conflictingUser.IsDeleted)
        {
            return null;
        }

        var conflictingEmployee = await employeeRepository.GetByUserIdAsync(userId, cancellationToken);
        if (conflictingEmployee is not null && !conflictingEmployee.IsDeleted)
        {
            return $"{conflictingEmployee.EmployeeCode} - {conflictingUser.FullName}";
        }

        var conflictingMember = await memberRepository.GetByUserIdAsync(userId, cancellationToken);
        if (conflictingMember is not null && !conflictingMember.IsDeleted)
        {
            return $"{conflictingMember.MemberCode} - {conflictingUser.FullName}";
        }

        if (conflictingEmployee is not null || conflictingMember is not null)
        {
            return null;
        }

        return conflictingUser.FullName;
    }
}
