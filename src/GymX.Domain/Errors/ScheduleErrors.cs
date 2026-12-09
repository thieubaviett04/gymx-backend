using GymX.Domain.Common.Models;

namespace GymX.Domain.Errors;

public static class ScheduleErrors
{
    public static readonly Error NotFound =
        Error.NotFound("Schedule.NotFound", "Không tìm thấy ca làm việc.");

    public static readonly Error NotPending =
        Error.Conflict("Schedule.NotPending", "Chỉ có thể duyệt ca làm việc đang ở trạng thái chờ duyệt.");

    public static readonly Error ShiftNotFound =
        Error.NotFound("Shift.NotFound", "Không tìm thấy ca làm việc hoặc ca đã ngưng hoạt động.");

    public static readonly Error ShiftInactive =
        Error.Conflict("Shift.Inactive", "Ca làm việc không còn hoạt động.");

    public static readonly Error PastDate =
        Error.Conflict("Schedule.PastDate", "Không thể thao tác với ca làm việc ở ngày trong quá khứ.");

    public static readonly Error AlreadyCancelled =
        Error.Conflict("Schedule.AlreadyCancelled", "Ca làm việc này đã được hủy trước đó.");

    public static readonly Error AlreadyRejected =
        Error.Conflict("Schedule.AlreadyRejected", "Ca làm việc này đã được từ chối trước đó.");

    public static readonly Error InvalidState =
        Error.Conflict("Schedule.InvalidState", "Trạng thái ca làm việc không hợp lệ cho thao tác này.");

    public static readonly Error HasAttendance =
        Error.Conflict("Schedule.HasAttendance", "Nhân viên đã chấm công cho ca này, không thể thay đổi.");

    public static readonly Error DuplicateEntry =
        Error.Conflict("Schedule.DuplicateEntry", "Nhân viên đã có lịch ở ca làm việc này.");

    public static readonly Error ShiftFull =
        Error.Conflict("Schedule.ShiftFull", "Ca làm việc đã đủ số lượng nhân sự tối đa theo quy định.");

    public static readonly Error SameEmployee =
        Error.Conflict("Schedule.SameEmployee", "Nhân viên thay thế phải khác nhân viên hiện tại.");
}
