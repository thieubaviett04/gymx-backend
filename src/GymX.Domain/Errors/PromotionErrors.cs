using GymX.Domain.Common.Models;

namespace GymX.Domain.Errors;

public static class PromotionErrors
{
    public static Error NotFound(Guid id) =>
        Error.NotFound("Promotion.NotFound", $"Không tìm thấy chương trình khuyến mãi với mã ID '{id}'.");

    public static readonly Error NameAlreadyExists =
        Error.Conflict("Promotion.NameAlreadyExists", "Tên chương trình khuyến mãi đã tồn tại.");

    public static readonly Error InvalidDiscountType =
        Error.Validation("Promotion.InvalidDiscountType", "Loại giảm giá không hợp lệ. Chỉ chấp nhận PERCENT hoặc FIXED.");

    public static readonly Error InvalidDiscountValue =
        Error.Validation("Promotion.InvalidDiscountValue", "Mức giảm giá không hợp lệ.");
}
