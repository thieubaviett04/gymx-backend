using GymX.Domain.Common.Models;

namespace GymX.Domain.Errors;

public static class PenaltyRuleErrors
{
    public static readonly Error NotFound =
        Error.NotFound("PenaltyRule.NotFound", "Không tìm thấy thông tin quy định phạt.");

    public static readonly Error CodeCollision =
        Error.Conflict("PenaltyRule.CodeCollision", "Không thể sinh mã quy định phạt. Vui lòng thử lại.");
}
