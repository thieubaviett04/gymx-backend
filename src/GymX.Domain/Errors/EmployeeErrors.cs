using GymX.Domain.Common.Models;

namespace GymX.Domain.Errors;

public static class EmployeeErrors
{
    public static readonly Error NotFound =
        Error.NotFound("Employee.NotFound", "Không tìm thấy thông tin nhân viên.");

    public static readonly Error ProfileNotFound =
        Error.NotFound("Employee.NotFound", "Không tìm thấy hồ sơ nhân viên của bạn.");

    public static readonly Error InvalidStatus =
        Error.Validation("Employee.InvalidStatus", "Trạng thái nhân viên không hợp lệ.");

    public static readonly Error Inactive =
        Error.Conflict("Employee.Inactive", "Chỉ có thể thao tác cho nhân viên đang làm việc.");

    public static readonly Error NationalIdExists =
        Error.Conflict("Employee.NationalIdExists", "Số CCCD/CMND này đã tồn tại trong hệ thống.");

    public static readonly Error CodeCollision =
        Error.Conflict("Employee.CodeCollision", "Không thể tạo tài khoản nhân viên do xung đột dữ liệu duy nhất. Vui lòng thử lại.");

    public static readonly Error PerformerNotFound =
        Error.NotFound("Employee.PerformerNotFound", "Không tìm thấy nhân viên thực hiện được chọn.");
}
