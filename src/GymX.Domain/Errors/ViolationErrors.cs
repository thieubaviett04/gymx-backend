using GymX.Domain.Common.Models;

namespace GymX.Domain.Errors;

public static class ViolationErrors
{
    public static readonly Error NotFound =
        Error.NotFound("Violation.NotFound", "Biên bản vi phạm không tồn tại trong hệ thống.");

    public static readonly Error AlreadyCancelled =
        Error.Conflict("Violation.AlreadyCancelled", "Biên bản vi phạm này đã bị hủy trước đó.");

    public static readonly Error PayrollPeriodClosed =
        Error.Conflict("Violation.PayrollPeriodClosed", "Thời gian vi phạm thuộc kỳ tính lương đã được chốt và duyệt.");

    public static readonly Error EmployeeNotFound =
        Error.NotFound("Violation.EmployeeNotFound", "Nhân viên được chọn không tồn tại trong hệ thống.");

    public static readonly Error EmployeeNotActive =
        Error.Validation("Violation.EmployeeNotActive", "Nhân viên đã nghỉ việc hoặc không ở trạng thái hoạt động.");

    public static readonly Error PenaltyRuleNotFound =
        Error.NotFound("Violation.PenaltyRuleNotFound", "Quy định phạt không tồn tại trong hệ thống.");

    public static readonly Error PenaltyRuleNotActive =
        Error.Validation("Violation.PenaltyRuleNotActive", "Quy định phạt này đã ngừng áp dụng hoặc chưa được kích hoạt.");

    public static readonly Error OccurredBeforeRuleEffectiveDate =
        Error.Validation("Violation.OccurredBeforeRuleEffectiveDate", "Thời gian vi phạm không được xảy ra trước ngày quy định bắt đầu có hiệu lực.");

    public static readonly Error CodeGenerationFailed =
        Error.Conflict("Violation.CodeGenerationFailed", "Không thể sinh mã biên bản vi phạm do xung đột dữ liệu. Vui lòng thử lại.");
}
