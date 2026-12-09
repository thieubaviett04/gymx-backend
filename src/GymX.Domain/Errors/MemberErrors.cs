using GymX.Domain.Common.Models;

namespace GymX.Domain.Errors;

public static class MemberErrors
{
    public static readonly Error NotFound =
        Error.NotFound("Member.NotFound", "Không tìm thấy thông tin hội viên.");

    public static readonly Error ProfileNotFound =
        Error.NotFound("Member.NotFound", "Không tìm thấy hồ sơ hội viên của bạn.");

    public static readonly Error TargetNotFound =
        Error.NotFound("Member.TargetNotFound", "Không tìm thấy thông tin hội viên nhận chuyển nhượng.");

    public static readonly Error InvalidStatus =
        Error.Validation("Member.InvalidStatus", "Trạng thái hội viên không hợp lệ.");

    public static readonly Error HasActivePackage =
        Error.Conflict("Member.HasActivePackage", "Không thể xóa hội viên đang có gói tập hoạt động hoặc đang bảo lưu.");

    public static readonly Error AccountLocked =
        Error.Forbidden("Member.AccountLocked", "Hội viên đã bị khóa tài khoản, không thể đăng ký hợp đồng gói tập mới.");

    public static readonly Error AccountSuspended =
        Error.Forbidden("Member.AccountSuspended", "Hội viên đang trong thời gian tạm ngưng sử dụng dịch vụ, không thể đăng ký hợp đồng mới.");

    public static readonly Error StatusRestricted =
        Error.Forbidden("Member.StatusRestricted", "Hội viên đang bị tạm ngưng dịch vụ hoặc đã khóa tài khoản, không thể gia hạn hợp đồng.");

    public static readonly Error TargetStatusRestricted =
        Error.Forbidden("Member.TargetStatusRestricted", "Hội viên nhận sang nhượng đang bị tạm ngưng dịch vụ hoặc đã khóa tài khoản.");

    public static readonly Error UnlockDateBeforeSuspendedStart =
        Error.Validation("Member.UnlockDateBeforeSuspendedStart", "Ngày mở khóa không được trước ngày bắt đầu tạm khóa.");

    public static readonly Error UnlockDateExceedsSuspendedUntil =
        Error.Validation("Member.UnlockDateExceedsSuspendedUntil", "Ngày mở khóa không được vượt quá ngày kết thúc tạm khóa.");
}
