using GymX.Application.Common.Interfaces;
using GymX.Application.Common.Interfaces.Repositories;
using GymX.Domain.Common.Models;
using GymX.Domain.Constants;
using MediatR;

namespace GymX.Application.Modules.Notifications.Queries.GetUnreadNotificationCount;

public class GetUnreadNotificationCountQueryHandler(
    ICurrentUserService currentUserService,
    INotificationRepository notificationRepository,
    IUserRepository userRepository)
    : IRequestHandler<GetUnreadNotificationCountQuery, Result<int>>
{
    public async Task<Result<int>> Handle(
        GetUnreadNotificationCountQuery request,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrEmpty(currentUserService.UserId) || !Guid.TryParse(currentUserService.UserId, out var userId))
        {
            return Result.Failure<int>(
                Error.Unauthorized("Auth.Unauthorized", "Vui lòng đăng nhập để thực hiện thao tác này."));
        }

        var audiences = await userRepository.GetNotificationAudiencesByUserIdsAsync([userId], cancellationToken);
        var allowedTypes = audiences.TryGetValue(userId, out var audience)
            ? NotificationRolePolicy.GetAllowedTypes(audience.Roles, audience.HasEmployeeProfile)
            : null;

        var count = await notificationRepository.GetUnreadCountAsync(userId, allowedTypes, cancellationToken);
        return Result.Success(count);
    }
}
