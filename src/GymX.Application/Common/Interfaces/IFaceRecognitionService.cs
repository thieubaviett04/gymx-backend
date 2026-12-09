using GymX.Domain.Common.Models;

namespace GymX.Application.Common.Interfaces;

public record FaceSearchMatch(string FaceToken, double Confidence);

public interface IFaceRecognitionService
{
    Task<Result<string>> RegisterFaceAsync(byte[] imageBytes, CancellationToken cancellationToken = default);

    Task<Result<string>> DetectFaceAsync(
        byte[] imageBytes,
        CancellationToken cancellationToken = default,
        bool skipQualityChecks = false);

    Task<Result<IReadOnlyList<FaceSearchMatch>>> SearchFacesInFaceSetAsync(
        string faceToken,
        int maxResults = 5,
        CancellationToken cancellationToken = default);

    Task<Result> AddFaceToFaceSetAsync(string faceToken, CancellationToken cancellationToken = default);

    Task<Result> RemoveFaceFromFaceSetAsync(string faceToken, CancellationToken cancellationToken = default);

    Task<Result<string>> IdentifyFaceAsync(
        byte[] imageBytes,
        IEnumerable<string>? candidateFaceTokens = null,
        CancellationToken cancellationToken = default);

    Task<Result<double>> CompareFacesAsync(
        string faceToken1,
        string faceToken2,
        CancellationToken cancellationToken = default);

    Task<Result<double>> CompareFaceWithImageAsync(
        string faceToken1,
        byte[] imageBytes2,
        CancellationToken cancellationToken = default);
}
