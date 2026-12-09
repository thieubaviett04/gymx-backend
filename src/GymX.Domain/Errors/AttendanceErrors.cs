using GymX.Domain.Common.Models;

namespace GymX.Domain.Errors;

public static class AttendanceErrors
{
    public static readonly Error NotFound =
        Error.NotFound("Attendance.NotFound", "Không tìm thấy phiên chấm công.");

    public static readonly Error NoEnrolledEmployees =
        Error.NotFound("Attendance.NoEnrolledEmployees", "Chưa có nhân viên nào đăng ký FaceID để đối chiếu.");

    public static readonly Error FaceNotMatched =
        Error.NotFound("Attendance.FaceNotMatched", "Không nhận diện được khuôn mặt nhân viên.");

    public static readonly Error NotCheckedInYet =
        Error.Validation("Attendance.NotCheckedInYet", "Phiên chấm công chưa có giờ check-in.");

    public static readonly Error AlreadyCheckedOut =
        Error.Conflict("Attendance.AlreadyCheckedOut", "Phiên chấm công này đã check-out.");

    public static readonly Error AlreadyCompletedToday =
        Error.Conflict("Attendance.AlreadyCompletedToday", "Nhân viên đã hoàn thành các ca làm việc hôm nay.");

    public static readonly Error InvalidCheckOutTime =
        Error.Validation("Attendance.InvalidCheckOutTime", "Giờ check-out không được sớm hơn giờ check-in.");

    public static readonly Error InvalidDateRange =
        Error.Validation("Attendance.InvalidDateRange", "Ngày bắt đầu không được lớn hơn ngày kết thúc.");

    public static readonly Error NoApprovedShiftToday =
        Error.Validation("Attendance.NoApprovedShiftToday", "Nhân viên chưa có ca được duyệt hôm nay.");

    public static readonly Error ReloadFailed =
        Error.Failure("Attendance.ReloadFailed", "Không thể tải lại phiên chấm công.");
}
