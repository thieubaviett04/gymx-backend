using GymX.Application.Modules.Notifications.DTOs;
using GymX.Domain.Common.Models;
using GymX.Domain.Entities.Notifications;

namespace GymX.Application.Common.Interfaces.Repositories;

public interface INotificationRepository : IGenericRepository<Notification>
{
    Task<PagedResult<NotificationDto>> GetByUserIdAsync(
        Guid userId,
        bool? isRead,
        string? notificationType,
        int pageIndex,
        int pageSize,
        IReadOnlyCollection<string>? allowedNotificationTypes = null,
        CancellationToken cancellationToken = default);

    Task<int> GetUnreadCountAsync(
        Guid userId,
        IReadOnlyCollection<string>? allowedNotificationTypes = null,
        CancellationToken cancellationToken = default);

    Task<int> MarkAllAsReadAsync(
        Guid userId,
        CancellationToken cancellationToken = default);
}
