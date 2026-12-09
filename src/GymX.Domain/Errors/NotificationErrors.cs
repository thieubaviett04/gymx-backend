using GymX.Domain.Common.Models;

namespace GymX.Domain.Errors;

public static class NotificationErrors
{
    public static readonly Error NotFound =
        Error.NotFound("Notification.NotFound", "Không tìm thấy thông báo.");

    public static readonly Error Forbidden =
        Error.Forbidden("Notification.Forbidden", "Bạn không có quyền thao tác trên thông báo này.");
}
