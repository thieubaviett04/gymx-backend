using GymX.Application.Common.Interfaces;
using GymX.Application.Common.Interfaces.Repositories;
using GymX.Application.Modules.Notifications.DTOs;
using GymX.Domain.Common.Models;
using GymX.Domain.Constants;
using MediatR;

namespace GymX.Application.Modules.Notifications.Queries.GetMyNotifications;

public class GetMyNotificationsQueryHandler(
    ICurrentUserService currentUserService,
    INotificationRepository notificationRepository,
    IUserRepository userRepository)
    : IRequestHandler<GetMyNotificationsQuery, Result<PagedResult<NotificationDto>>>
{
    public async Task<Result<PagedResult<NotificationDto>>> Handle(
        GetMyNotificationsQuery request,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrEmpty(currentUserService.UserId) || !Guid.TryParse(currentUserService.UserId, out var userId))
        {
            return Result.Failure<PagedResult<NotificationDto>>(
                Error.Unauthorized("Auth.Unauthorized", "Vui lòng đăng nhập để thực hiện thao tác này."));
        }

        var pageIndex = request.PageIndex <= 0 ? 1 : request.PageIndex;
        var pageSize = request.PageSize <= 0 ? 20 : (request.PageSize > 100 ? 100 : request.PageSize);

        var audiences = await userRepository.GetNotificationAudiencesByUserIdsAsync([userId], cancellationToken);
        var allowedTypes = audiences.TryGetValue(userId, out var audience)
            ? NotificationRolePolicy.GetAllowedTypes(audience.Roles, audience.HasEmployeeProfile)
            : null;

        var result = await notificationRepository.GetByUserIdAsync(
            userId,
            request.IsRead,
            request.NotificationType,
            pageIndex,
            pageSize,
            allowedTypes,
            cancellationToken);

        return Result.Success(result);
    }
}
