using GymX.Domain.Common.Models;
using GymX.Domain.Entities.Identity;

namespace GymX.Application.Common.Interfaces;

public interface IFaceEnrollmentService
{
    string EncodeFaceTemplate(byte[] imageBytes);

    Task<Result<double>> CompareWithAutoRefreshAsync(
        string probeFaceToken,
        FaceData targetFaceData,
        CancellationToken cancellationToken = default);

    Task<Result> EnsureNoDuplicateFaceAsync(
        string newFaceToken,
        Guid currentUserId,
        CancellationToken cancellationToken = default);
}
