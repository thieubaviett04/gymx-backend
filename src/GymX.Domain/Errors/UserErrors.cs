using GymX.Domain.Common.Models;

namespace GymX.Domain.Errors;

public static class UserErrors
{
    public static readonly Error NotFound =
        Error.NotFound("User.NotFound", "Không tìm thấy thông tin người dùng.");

    public static readonly Error EmailExists =
        Error.Conflict("User.EmailExists", "Email này đã được sử dụng trong hệ thống.");

    public static readonly Error PhoneExists =
        Error.Conflict("User.PhoneExists", "Số điện thoại này đã được sử dụng trong hệ thống.");
}
