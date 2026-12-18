using GymX.Domain.Common.Models;

namespace GymX.Domain.Errors;

public static class SalaryFormulaErrors
{
    public static Error NotFound(Guid id) =>
        Error.NotFound("SalaryFormula.NotFound", $"Không tìm thấy công thức tính lương với mã ID '{id}'.");

    public static readonly Error NameAlreadyExists =
        Error.Conflict("SalaryFormula.NameAlreadyExists", "Tên công thức tính lương đã tồn tại trong hệ thống.");

    public static readonly Error InvalidTargetRole =
        Error.Validation("SalaryFormula.InvalidTargetRole", "Vai trò áp dụng không hợp lệ. Chỉ chấp nhận TRAINER hoặc RECEPTIONIST.");

    public static readonly Error InvalidBaseRate =
        Error.Validation("SalaryFormula.InvalidBaseRate", "Mức lương cơ bản phải là số không âm (>= 0).");

    public static readonly Error InvalidStandardWorkDays =
        Error.Validation("SalaryFormula.InvalidStandardWorkDays", "Số ngày công chuẩn trong tháng phải từ 1 đến 31 ngày.");

    public static readonly Error InvalidPricePerPtSession =
        Error.Validation("SalaryFormula.InvalidPricePerPtSession", "Tỷ lệ thù lao dạy PT phải nằm trong khoảng từ 0% đến 70%.");

    public static readonly Error InvalidSalesCommissionPercent =
        Error.Validation("SalaryFormula.InvalidSalesCommissionPercent", "Tỷ lệ hoa hồng bán gói phải nằm trong khoảng từ 0% đến 20%.");

    public static readonly Error EffectiveDateInPast =
        Error.Validation("SalaryFormula.EffectiveDateInPast", "Ngày áp dụng công thức mới không được là ngày trong quá khứ.");

    public static readonly Error CannotModifyInUse =
        Error.Conflict("SalaryFormula.CannotModifyInUse", "Không thể xóa hoặc sửa công thức này do đã được áp dụng trong kỳ tính lương đã khóa.");

    public static readonly Error CannotDeleteActive =
        Error.Conflict("SalaryFormula.CannotDeleteActive", "Chỉ có thể xóa công thức lương đang ở trạng thái ngừng áp dụng.");

    public static readonly Error CannotDeleteInUse =
        Error.Conflict("SalaryFormula.CannotDeleteInUse", "Không thể xóa công thức này do đã được gắn với kỳ tính lương trong hệ thống.");
}
