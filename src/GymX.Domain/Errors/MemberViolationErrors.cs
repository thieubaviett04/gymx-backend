using GymX.Domain.Common.Models;

namespace GymX.Domain.Errors;

public static class MemberViolationErrors
{
    public static readonly Error NotFound =
        Error.NotFound("MemberViolation.NotFound", "Biên bản vi phạm hội viên không tồn tại.");

    public static readonly Error AlreadyReviewed =
        Error.Conflict("MemberViolation.AlreadyReviewed", "Biên bản vi phạm này đã được xử lý trước đó.");

    public static readonly Error MemberNotFound =
        Error.NotFound("MemberViolation.MemberNotFound", "Hội viên được chọn không tồn tại trong hệ thống.");

    public static readonly Error PenaltyRuleNotFound =
        Error.NotFound("MemberViolation.PenaltyRuleNotFound", "Quy định vi phạm không tồn tại trong hệ thống.");

    public static readonly Error PenaltyRuleNotActive =
        Error.Validation("MemberViolation.PenaltyRuleNotActive", "Quy định này đã ngừng áp dụng hoặc chưa kích hoạt.");

    public static readonly Error TargetAudienceMismatch =
        Error.Validation("MemberViolation.TargetAudienceMismatch", "Quy định này không nằm trong nhóm nội quy dành cho hội viên.");

    public static readonly Error OccurredBeforeRuleEffectiveDate =
        Error.Validation("MemberViolation.OccurredBeforeRuleEffectiveDate", "Thời gian vi phạm không được xảy ra trước ngày quy định bắt đầu có hiệu lực.");

    public static readonly Error CodeGenerationFailed =
        Error.Conflict("MemberViolation.CodeGenerationFailed", "Không thể sinh mã biên bản vi phạm do xung đột dữ liệu. Vui lòng thử lại.");
}
