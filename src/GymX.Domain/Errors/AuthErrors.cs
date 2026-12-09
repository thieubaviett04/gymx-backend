using GymX.Domain.Common.Models;

namespace GymX.Domain.Errors;

public static class AuthErrors
{
    public static readonly Error Unauthorized =
        Error.Unauthorized("Auth.Unauthorized", "Vui lòng đăng nhập để thực hiện thao tác này.");

    public static readonly Error InvalidToken =
        Error.Validation("Auth.InvalidToken", "Phiên đặt lại mật khẩu đã hết hạn hoặc không hợp lệ.");

    public static readonly Error InvalidGoogleToken =
        Error.Unauthorized("Auth.Google", "Mã xác thực Google không hợp lệ.");

    public static readonly Error UnverifiedEmail =
        Error.Forbidden("Auth.UnverifiedEmail", "Tài khoản chưa xác thực email. Vui lòng xác thực mã OTP gửi về email.");

    public static readonly Error InvalidCredentials =
        Error.Unauthorized("Auth.InvalidCredentials", "Email hoặc mật khẩu không chính xác.");

    public static readonly Error GoogleAccountOnly =
        Error.Unauthorized("Auth.InvalidCredentials", "Tài khoản này được đăng ký bằng Google. Vui lòng đăng nhập bằng Google.");

    public static readonly Error GooglePasswordChangeNotAllowed =
        Error.Validation("Auth.GoogleAccount", "Tài khoản đăng ký qua Google không hỗ trợ đổi mật khẩu.");

    public static readonly Error WrongPassword =
        Error.Validation("Auth.WrongPassword", "Mật khẩu hiện tại không chính xác.");

    public static readonly Error InvalidRefreshToken =
        Error.Unauthorized("Auth.InvalidRefreshToken", "Refresh token không hợp lệ hoặc không tồn tại.");

    public static readonly Error InvalidOtp =
        Error.Validation("Auth.InvalidOtp", "Mã OTP không chính xác hoặc đã hết hạn.");

    public static readonly Error EmailExists =
        Error.Conflict("Auth.EmailExists", "Email này đã được đăng ký trong hệ thống.");

    public static readonly Error PhoneExists =
        Error.Conflict("Auth.PhoneExists", "Số điện thoại này đã được sử dụng. Vui lòng dùng số khác.");

    public static readonly Error EmailFailed =
        Error.Failure("Auth.EmailFailed", "Hệ thống đang gặp sự cố khi gửi email. Vui lòng thử lại sau.");

    public static readonly Error UserNotFound =
        Error.NotFound("Auth.UserNotFound", "Không tìm thấy tài khoản người dùng.");

    public static readonly Error RoleNotFound =
        Error.NotFound("Auth.RoleNotFound", "Không tìm thấy vai trò mặc định trong hệ thống.");
}
