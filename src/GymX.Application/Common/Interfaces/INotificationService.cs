using GymX.Application.Modules.Notifications.DTOs;
using GymX.Domain.Constants;

namespace GymX.Application.Common.Interfaces;

public interface INotificationService
{
    Task<NotificationDto> SendNotificationAsync(
        Guid userId,
        string title,
        string content,
        string notificationType,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<NotificationDto>> SendBatchNotificationsAsync(
        IEnumerable<Guid> userIds,
        string title,
        string content,
        string notificationType,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<NotificationDto>> SendToRoleAsync(
        string roleCode,
        string title,
        string content,
        string notificationType,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<NotificationDto>> SendToDeskReceptionistsAsync(
        string title,
        string content,
        string notificationType,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<NotificationDto>> SendToAdminsAsync(
        string title,
        string content,
        string notificationType,
        CancellationToken cancellationToken = default);

    Task NotifyActivityAsync(
        string title,
        string actionDescription,
        string notificationType = NotificationType.System,
        IEnumerable<Guid>? additionalRecipientUserIds = null,
        CancellationToken cancellationToken = default);
}
