using System.Reflection;
using GymX.Application.Common.Interfaces;
using GymX.Application.Common.Interfaces.Repositories;
using GymX.Domain.Common.Models;
using GymX.Domain.Constants.Identity;
using GymX.Domain.Entities.Employees;
using GymX.Domain.Entities.Identity;
using GymX.Domain.Entities.Members;
using GymX.Domain.Errors;
using GymX.Infrastructure.Services;
using Microsoft.Extensions.Logging.Abstractions;

namespace GymX.Infrastructure.Tests.Services.Face;

public sealed class FaceEnrollmentServiceTests
{
    [Fact]
    public async Task EnsureNoDuplicateFace_ShouldCompareStoredImageDirectly_WhenExistingTokenOlderThan48Hours()
    {
        var existingUser = User.CreateWithPassword("existing@gymx.vn", "Nguyen Van A", "hash");
        var newUser = User.CreateWithPassword("new@gymx.vn", "Tran Van B", "hash");
        var existingEmployee = Employee.Create(existingUser.Id, "NV0001", "TRAINER", 5_000_000m, new DateOnly(2026, 1, 1));

        var encodedImage = $"{FaceRecognitionDefaults.ImageTemplatePrefix}{Convert.ToBase64String([10, 20, 30, 40])}";
        var staleFace = FaceData.Create(existingUser.Id, "expired_token_123", encodedImage);
        SetEnrolledAt(staleFace, DateTime.UtcNow.AddDays(-5));

        var faceRecognition = new StubFaceRecognitionService
        {
            CompareWithImageResult = Result.Success(91.5)
        };
        var service = CreateService([staleFace], faceRecognition, [existingEmployee], [existingUser, newUser]);

        var result = await service.EnsureNoDuplicateFaceAsync("fresh_probe_token", newUser.Id);

        Assert.True(result.IsFailure);
        Assert.Equal("FaceRecognition.FaceAlreadyEnrolledToAnother", result.Error.Code);
        Assert.Contains("NV0001 - Nguyen Van A", result.Error.Description);
        Assert.Equal(0, faceRecognition.CompareTokensCallCount);
        Assert.Equal(1, faceRecognition.CompareWithImageCallCount);
    }

    [Fact]
    public async Task CompareWithAutoRefresh_ShouldFallbackToStoredImage_WhenFreshTokenReturnsInvalidFaceToken()
    {
        var userId = Guid.NewGuid();
        var encodedImage = $"{FaceRecognitionDefaults.ImageTemplatePrefix}{Convert.ToBase64String([1, 2, 3, 4])}";
        var freshFace = FaceData.Create(userId, "fresh_but_evicted_token", encodedImage);

        var faceRecognition = new StubFaceRecognitionService
        {
            CompareTokensResult = Result.Failure<double>(
                Error.Validation("FaceRecognition.InvalidFaceToken", "Face token đã hết hạn.")),
            CompareWithImageResult = Result.Success(88.2)
        };
        var service = CreateService([freshFace], faceRecognition, [], []);

        var result = await service.CompareWithAutoRefreshAsync("probe_token", freshFace);

        Assert.True(result.IsSuccess);
        Assert.Equal(88.2, result.Value);
        Assert.Equal(1, faceRecognition.CompareTokensCallCount);
        Assert.Equal(1, faceRecognition.CompareWithImageCallCount);
    }

    [Fact]
    public async Task EnsureNoDuplicateFace_ShouldFailClosed_WhenFaceComparisonServiceErrors()
    {
        var existingUser = User.CreateWithPassword("existing@gymx.vn", "Nguyen Van A", "hash");
        var newUser = User.CreateWithPassword("new@gymx.vn", "Tran Van B", "hash");
        var encodedImage = $"{FaceRecognitionDefaults.ImageTemplatePrefix}{Convert.ToBase64String([5, 6, 7, 8])}";
        var staleFace = FaceData.Create(existingUser.Id, "expired_token", encodedImage);
        SetEnrolledAt(staleFace, DateTime.UtcNow.AddDays(-4));

        var faceRecognition = new StubFaceRecognitionService
        {
            CompareWithImageResult = Result.Failure<double>(
                Error.Failure("FaceRecognition.CompareFailed", "Rate limit exceeded"))
        };
        var service = CreateService([staleFace], faceRecognition, [], [existingUser, newUser]);

        var result = await service.EnsureNoDuplicateFaceAsync("probe_token", newUser.Id);

        Assert.True(result.IsFailure);
        Assert.Equal(EmployeeFaceErrors.DuplicateCheckUnavailable.Code, result.Error.Code);
    }

    private static FaceEnrollmentService CreateService(
        List<FaceData> faces,
        IFaceRecognitionService faceRecognition,
        Employee[] employees,
        User[] users)
    {
        var faceRepo = CreateProxy<IFaceDataRepository>(method =>
        {
            if (method.Name == nameof(IFaceDataRepository.GetActiveExcludingUserAsync))
            {
                return args =>
                {
                    var excludeId = (Guid)args![0]!;
                    IReadOnlyList<FaceData> list = faces
                        .Where(x => x.UserId != excludeId && x.Status == FaceDataStatus.Active)
                        .ToList();
                    return Task.FromResult(list);
                };
            }

            return null;
        });

        var empRepo = CreateProxy<IEmployeeRepository>(method =>
        {
            if (method.Name == nameof(IEmployeeRepository.GetByUserIdAsync))
            {
                return args =>
                {
                    var uid = (Guid)args![0]!;
                    return Task.FromResult(employees.FirstOrDefault(e => e.UserId == uid));
                };
            }

            return null;
        });

        var memberRepo = CreateProxy<IMemberRepository>(method =>
        {
            if (method.Name == nameof(IMemberRepository.GetByUserIdAsync))
            {
                return _ => Task.FromResult<Member?>(null);
            }

            return null;
        });

        var userRepo = CreateProxy<IUserRepository>(method =>
        {
            if (method.Name == nameof(IUserRepository.GetByIdAsync))
            {
                return args =>
                {
                    var uid = (Guid)args![0]!;
                    return Task.FromResult(users.FirstOrDefault(u => u.Id == uid));
                };
            }

            return null;
        });

        return new FaceEnrollmentService(
            faceRepo,
            faceRecognition,
            empRepo,
            memberRepo,
            userRepo,
            NullLogger<FaceEnrollmentService>.Instance);
    }

    private static TInterface CreateProxy<TInterface>(
        Func<MethodInfo, Func<object?[]?, object?>?> resolver) where TInterface : class
    {
        var proxy = DispatchProxy.Create<TInterface, DelegateProxy>();
        ((DelegateProxy)(object)proxy).Resolver = resolver;
        return proxy;
    }

    public class DelegateProxy : DispatchProxy
    {
        public Func<MethodInfo, Func<object?[]?, object?>?> Resolver { get; set; } = _ => null;

        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
        {
            if (targetMethod is null) return null;
            var handler = Resolver(targetMethod);
            if (handler is not null) return handler(args);
            throw new NotImplementedException($"Unexpected call to {targetMethod.DeclaringType?.Name}.{targetMethod.Name}");
        }
    }

    private static void SetEnrolledAt(FaceData faceData, DateTime utcTime)
    {
        var prop = typeof(FaceData).GetProperty(nameof(FaceData.EnrolledAt), BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)!;
        prop.SetValue(faceData, utcTime);
    }

    private sealed class StubFaceRecognitionService : IFaceRecognitionService
    {
        public int CompareTokensCallCount { get; private set; }
        public int CompareWithImageCallCount { get; private set; }
        public Result<double> CompareTokensResult { get; set; } = Result.Success(10.0);
        public Result<double> CompareWithImageResult { get; set; } = Result.Success(10.0);

        public Task<Result<string>> RegisterFaceAsync(byte[] imageBytes, CancellationToken cancellationToken = default)
            => Task.FromResult(Result.Success("token"));

        public Task<Result<string>> DetectFaceAsync(byte[] imageBytes, CancellationToken cancellationToken = default, bool skipQualityChecks = false)
            => Task.FromResult(Result.Success("token"));

        public Task<Result<string>> IdentifyFaceAsync(byte[] imageBytes, IEnumerable<string>? candidateFaceTokens = null, CancellationToken cancellationToken = default)
            => Task.FromResult(Result.Success("token"));

        public Task<Result<double>> CompareFacesAsync(string faceToken1, string faceToken2, CancellationToken cancellationToken = default)
        {
            CompareTokensCallCount++;
            return Task.FromResult(CompareTokensResult);
        }

        public Task<Result<double>> CompareFaceWithImageAsync(string faceToken1, byte[] imageBytes2, CancellationToken cancellationToken = default)
        {
            CompareWithImageCallCount++;
            return Task.FromResult(CompareWithImageResult);
        }

        public Task<Result<IReadOnlyList<FaceSearchMatch>>> SearchFacesInFaceSetAsync(string faceToken, int maxResults = 5, CancellationToken cancellationToken = default)
            => Task.FromResult(Result.Success<IReadOnlyList<FaceSearchMatch>>([]));

        public Task<Result> AddFaceToFaceSetAsync(string faceToken, CancellationToken cancellationToken = default)
            => Task.FromResult(Result.Success());

        public Task<Result> RemoveFaceFromFaceSetAsync(string faceToken, CancellationToken cancellationToken = default)
            => Task.FromResult(Result.Success());
    }
}
