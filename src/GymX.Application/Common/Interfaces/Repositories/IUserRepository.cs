using GymX.Application.Modules.Users.DTOs.Response;
using GymX.Domain.Entities.Identity;

namespace GymX.Application.Common.Interfaces.Repositories;

public interface IUserRepository : IGenericRepository<User>
{
    Task<User?> GetByEmailAsync(string email, CancellationToken cancellationToken = default);
    Task<User?> GetByPhoneNumberAsync(string phoneNumber, CancellationToken cancellationToken = default);
    Task<User?> GetByGoogleIdAsync(string googleId, CancellationToken cancellationToken = default);
    Task<List<string>> GetUserRolesAsync(Guid userId, CancellationToken cancellationToken = default);
    Task<UserProfileDto?> GetFullProfileAsync(Guid userId, CancellationToken cancellationToken = default);
    Task<User?> GetUserWithRolesByIdAsync(Guid userId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<Guid>> GetActiveUserIdsByRoleAsync(string roleCode, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<Guid>> GetActiveDeskReceptionistUserIdsAsync(CancellationToken cancellationToken = default);
    Task<Dictionary<Guid, (List<string> Roles, bool HasEmployeeProfile)>> GetNotificationAudiencesByUserIdsAsync(
        IEnumerable<Guid> userIds,
        CancellationToken cancellationToken = default);
    Task<(string FullName, List<string> Roles)?> GetActorSummaryAsync(Guid userId, CancellationToken cancellationToken = default);
    Task<bool> HasEmployeeProfileAsync(Guid userId, CancellationToken cancellationToken = default);
}
