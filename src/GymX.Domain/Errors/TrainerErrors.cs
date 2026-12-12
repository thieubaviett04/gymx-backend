using GymX.Domain.Common.Models;

namespace GymX.Domain.Errors;

public static class TrainerErrors
{
    public static readonly Error NotFound =
        Error.NotFound("Trainer.NotFound", "Không tìm thấy thông tin huấn luyện viên (PT).");

    public static readonly Error ContractNotFound =
        Error.NotFound("Trainer.ContractNotFound", "Không tìm thấy hợp đồng PT được phân công.");

    public static readonly Error ContractNotAssignedToTrainer =
        Error.Forbidden("Trainer.ContractNotAssigned", "Bạn không được phân công giảng dạy hợp đồng PT này.");

    public static readonly Error ContractNotActive =
        Error.Validation("Trainer.ContractNotActive", "Hợp đồng PT hiện không ở trạng thái đang hiệu lực.");

    public static readonly Error ContractNotStartedYet =
        Error.Validation("Trainer.ContractNotStartedYet", "Hợp đồng PT chưa đến ngày bắt đầu áp dụng.");

    public static readonly Error ContractExpired =
        Error.Validation("Trainer.ContractExpired", "Hợp đồng PT đã hết thời hạn sử dụng.");

    public static readonly Error NoRemainingSessions =
        Error.Validation("Trainer.NoRemainingSessions", "Hợp đồng PT đã hết số buổi tập còn lại.");

    public static readonly Error InvalidSessionDate =
        Error.Validation("Trainer.InvalidSessionDate", "Ngày hoàn thành buổi tập không hợp lệ.");

    public static readonly Error DocumentNotFound =
        Error.NotFound("Trainer.DocumentNotFound", "Không tìm thấy chứng chỉ huấn luyện viên.");

    public static readonly Error DocumentNotOwned =
        Error.Forbidden("Trainer.DocumentNotOwned", "Bạn không có quyền thao tác với chứng chỉ này.");

    public static readonly Error DocumentAlreadyReviewed =
        Error.Validation("Trainer.DocumentAlreadyReviewed", "Chứng chỉ này đã được xử lý phê duyệt trước đó.");

    public static readonly Error DocumentCannotDeleteReviewed =
        Error.Validation("Trainer.DocumentCannotDeleteReviewed", "Không thể xóa chứng chỉ đã được phê duyệt.");

    public static readonly Error InvalidDocumentDates =
        Error.Validation("Trainer.InvalidDocumentDates", "Ngày hết hạn phải lớn hơn hoặc bằng ngày cấp.");

    public static readonly Error InvalidDocumentType =
        Error.Validation("Trainer.InvalidDocumentType", "Loại chứng chỉ không hợp lệ.");

    public static readonly Error RejectionReasonRequired =
        Error.Validation("Trainer.RejectionReasonRequired", "Vui lòng nhập lý do từ chối chứng chỉ.");
}
