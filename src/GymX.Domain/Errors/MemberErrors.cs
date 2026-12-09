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
}
