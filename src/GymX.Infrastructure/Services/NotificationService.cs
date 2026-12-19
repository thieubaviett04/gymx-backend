using GymX.Application.Common.Utilities;
using GymX.Application.Common.Interfaces;
using GymX.Application.Common.Interfaces.Repositories;
using GymX.Application.Modules.Notifications.DTOs;
using GymX.Domain.Constants;
using GymX.Domain.Entities.Notifications;
using GymX.Infrastructure.Hubs;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Logging;

namespace GymX.Infrastructure.Services;

public class NotificationService(
    INotificationRepository notificationRepository,
    IUserRepository userRepository,
    ICurrentUserService currentUserService,
    IUnitOfWork unitOfWork,
    IHubContext<NotificationHub> hubContext,
    ILogger<NotificationService> logger)
    : INotificationService
{
    public async Task<NotificationDto> SendNotificationAsync(
        Guid userId,
        string title,
        string content,
        string notificationType,
        CancellationToken cancellationToken = default)
    {
        var normalizedType = NormalizeNotificationType(notificationType);
        var cleanTitle = NotificationFormatter.NormalizeText(title);
        var cleanContent = EnsureSentencePunctuation(NotificationFormatter.CompactContent(content));

        var audiences = await userRepository.GetNotificationAudiencesByUserIdsAsync([userId], cancellationToken);
        if (audiences.TryGetValue(userId, out var audience) &&
            !NotificationRolePolicy.CanReceive(audience.Roles, audience.HasEmployeeProfile, normalizedType))
        {
            return new NotificationDto
            {
                Id = Guid.Empty,
                UserId = userId,
                Title = cleanTitle,
                Content = cleanContent,
                NotificationType = normalizedType,
                IsRead = true,
                CreatedDate = DateTime.UtcNow
            };
        }

        var notification = Notification.Create(userId, cleanTitle, cleanContent, normalizedType);

        await notificationRepository.AddAsync(notification, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        var dto = MapToDto(notification);
        await hubContext.Clients.User(userId.ToString()).SendAsync("ReceiveNotification", dto, cancellationToken);

        return dto;
    }

    public async Task<IReadOnlyList<NotificationDto>> SendBatchNotificationsAsync(
        IEnumerable<Guid> userIds,
        string title,
        string content,
        string notificationType,
        CancellationToken cancellationToken = default)
    {
        var idList = userIds.Where(id => id != Guid.Empty).Distinct().ToList();
        if (idList.Count == 0)
        {
            return [];
        }

        var normalizedType = NormalizeNotificationType(notificationType);
        var audiences = await userRepository.GetNotificationAudiencesByUserIdsAsync(idList, cancellationToken);
        var permittedIds = idList
            .Where(uid => !audiences.TryGetValue(uid, out var audience) ||
                          NotificationRolePolicy.CanReceive(audience.Roles, audience.HasEmployeeProfile, normalizedType))
            .ToList();

        if (permittedIds.Count == 0)
        {
            return [];
        }

        var cleanTitle = NotificationFormatter.NormalizeText(title);
        var cleanContent = EnsureSentencePunctuation(NotificationFormatter.CompactContent(content));
        var notifications = permittedIds.Select(uid => Notification.Create(uid, cleanTitle, cleanContent, normalizedType)).ToList();

        await notificationRepository.AddRangeAsync(notifications, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        var dtos = notifications.Select(MapToDto).ToList();

        foreach (var dto in dtos)
        {
            await hubContext.Clients.User(dto.UserId.ToString()).SendAsync("ReceiveNotification", dto, cancellationToken);
        }

        return dtos;
    }

    public async Task<IReadOnlyList<NotificationDto>> SendToRoleAsync(
        string roleCode,
        string title,
        string content,
        string notificationType,
        CancellationToken cancellationToken = default)
    {
        var userIds = await userRepository.GetActiveUserIdsByRoleAsync(roleCode, cancellationToken);
        return await SendBatchNotificationsAsync(userIds, title, content, notificationType, cancellationToken);
    }

    public async Task<IReadOnlyList<NotificationDto>> SendToDeskReceptionistsAsync(
        string title,
        string content,
        string notificationType,
        CancellationToken cancellationToken = default)
    {
        var userIds = await userRepository.GetActiveDeskReceptionistUserIdsAsync(cancellationToken);
        return await SendBatchNotificationsAsync(userIds, title, content, notificationType, cancellationToken);
    }

    public Task<IReadOnlyList<NotificationDto>> SendToAdminsAsync(
        string title,
        string content,
        string notificationType,
        CancellationToken cancellationToken = default)
    {
        return SendToRoleAsync(RoleCode.Admin, title, content, notificationType, cancellationToken);
    }

    private static string NormalizeNotificationType(string? notificationType)
        => string.IsNullOrWhiteSpace(notificationType)
            ? NotificationType.System
            : notificationType.Trim().ToUpperInvariant();

    public async Task NotifyActivityAsync(
        string title,
        string actionDescription,
        string notificationType = NotificationType.System,
        IEnumerable<Guid>? additionalRecipientUserIds = null,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var actorPrefix = await ResolveActorPrefixAsync(cancellationToken);
            var fullContent = NotificationFormatter.FormatActivityContent(actorPrefix, actionDescription);

            var adminIds = await userRepository.GetActiveUserIdsByRoleAsync(RoleCode.Admin, cancellationToken);
            var recipientIds = adminIds
                .Concat(additionalRecipientUserIds ?? [])
                .Where(id => id != Guid.Empty)
                .Distinct()
                .ToList();

            if (recipientIds.Count == 0)
            {
                return;
            }

            await SendBatchNotificationsAsync(
                recipientIds,
                title,
                fullContent,
                notificationType,
                cancellationToken);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Không thể gửi thông báo hoạt động hệ thống: {Title}", title);
        }
    }

    private async Task<string> ResolveActorPrefixAsync(CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(currentUserService.UserId) ||
            !Guid.TryParse(currentUserService.UserId, out var userId))
        {
            return "Hệ thống";
        }

        var actor = await userRepository.GetActorSummaryAsync(userId, cancellationToken);
        if (actor is null)
        {
            return "Hệ thống";
        }

        return ResolvePrimaryRoleLabel(actor.Value.Roles);
    }

    private static string EnsureSentencePunctuation(string content)
    {
        if (string.IsNullOrEmpty(content))
        {
            return string.Empty;
        }

        return content.EndsWith('.') || content.EndsWith('!') || content.EndsWith('?')
            ? content
            : $"{content}.";
    }

    private static string ResolvePrimaryRoleLabel(IReadOnlyCollection<string> roles)
    {
        if (roles.Contains(RoleCode.Admin, StringComparer.OrdinalIgnoreCase))
        {
            return "Quản trị viên";
        }

        if (roles.Contains(RoleCode.Receptionist, StringComparer.OrdinalIgnoreCase))
        {
            return "Lễ tân";
        }

        if (roles.Contains(RoleCode.Trainer, StringComparer.OrdinalIgnoreCase))
        {
            return "Huấn luyện viên";
        }

        if (roles.Contains(RoleCode.Member, StringComparer.OrdinalIgnoreCase))
        {
            return "Hội viên";
        }

        return "Nhân sự";
    }

    private static NotificationDto MapToDto(Notification n) => new()
    {
        Id = n.Id,
        UserId = n.UserId,
        Title = n.Title,
        Content = n.Content,
        NotificationType = n.NotificationType,
        IsRead = n.IsRead,
        ReadAt = n.ReadAt,
        CreatedDate = n.CreatedDate
    };
}
