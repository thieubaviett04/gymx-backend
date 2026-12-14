using GymX.Domain.Common.Models;

namespace GymX.Domain.Errors;

public static class MemberPackageErrors
{
    public static readonly Error NotFound =
        Error.NotFound("MemberPackage.NotFound", "Không tìm thấy hợp đồng / gói tập của hội viên.");

    public static readonly Error NotActive =
        Error.Conflict("MemberPackage.NotActive", "Hợp đồng không ở trạng thái đang hiệu lực.");

    public static readonly Error InvalidStatus =
        Error.Conflict("MemberPackage.InvalidStatus", "Trạng thái hợp đồng không hợp lệ cho thao tác này.");

    public static readonly Error NotSuspended =
        Error.Conflict("MemberPackage.NotSuspended", "Gói tập không ở trạng thái bảo lưu.");

    public static readonly Error TrainerRequired =
        Error.Validation("MemberPackage.TrainerRequired", "Vui lòng chọn huấn luyện viên (PT) cho gói tập PT.");

    public static readonly Error InvalidStartDate =
        Error.Validation("MemberPackage.InvalidStartDate", "Ngày bắt đầu phải từ ngày hiện tại trở đi.");

    public static readonly Error InvalidActivationDate =
        Error.Validation("MemberPackage.InvalidActivationDate", "Ngày kích hoạt hợp đồng không hợp lệ.");

    public static readonly Error PastExtensionDateNotAllowed =
        Error.Validation("MemberPackage.PastExtensionDateNotAllowed", "Ngày gia hạn không được nhỏ hơn ngày hiện tại.");

    public static readonly Error PastFreezeDateNotAllowed =
        Error.Validation("MemberPackage.PastFreezeDateNotAllowed", "Ngày bắt đầu bảo lưu không được nhỏ hơn ngày hiện tại.");

    public static readonly Error PastCancelDateNotAllowed =
        Error.Validation("MemberPackage.PastCancelDateNotAllowed", "Ngày hủy không được nhỏ hơn ngày hiện tại.");

    public static readonly Error InvalidResumeDate =
        Error.Validation("MemberPackage.InvalidResumeDate", "Ngày mở bảo lưu không hợp lệ so với thời gian bảo lưu.");

    public static readonly Error FutureTransferDateNotAllowed =
        Error.Validation("MemberPackage.FutureTransferDateNotAllowed", "Ngày chuyển nhượng không được vượt quá ngày hiện tại.");

    public static readonly Error NoRemainingDaysToTransfer =
        Error.Validation("MemberPackage.NoRemainingDaysToTransfer", "Hợp đồng đã hết hạn hoặc không còn ngày sử dụng để chuyển nhượng.");

    public static readonly Error InvalidTargetMember =
        Error.Conflict("MemberPackage.InvalidTarget", "Không thể chuyển nhượng gói tập cho chính hội viên này.");

    public static readonly Error InvalidSequentialPackage =
        Error.Validation("MemberPackage.InvalidSequentialPackage", "Hợp đồng nối tiếp phải thuộc hội viên nhận, cùng gói tập và đang còn hiệu lực hoặc đang bảo lưu.");

    public static readonly Error TrainerMismatchForSequential =
        Error.Validation("MemberPackage.TrainerMismatchForSequential", "Hợp đồng nối tiếp gói PT phải cùng huấn luyện viên phụ trách.");

    public static readonly Error DuplicateTargetPackage =
        Error.Conflict("MemberPackage.DuplicateTargetPackage", "Hội viên nhận đang sở hữu gói tập này. Vui lòng chọn hợp đồng nối tiếp.");

    public static readonly Error LockedByViolation =
        Error.Conflict("MemberPackage.LockedByViolation", "Hợp đồng này đã bị khóa do vi phạm nội quy, không thể gia hạn.");

    public static readonly Error CannotReinstateViolationSuspended =
        Error.Conflict("MemberPackage.CannotReinstateViolationSuspended", "Gói tập đang bị tạm ngưng do vi phạm. Vui lòng mở khóa từ hồ sơ hội viên.");

    public static readonly Error CannotRenewPendingOrInactive =
        Error.Conflict("MemberPackage.CannotRenewPendingOrInactive", "Không thể gia hạn hợp đồng đang chờ ký, chờ thanh toán, đã hủy hoặc đã sang nhượng.");

    public static readonly Error CannotActivateUnpaid =
        Error.Conflict("MemberPackage.CannotActivateUnpaid", "Không thể kích hoạt hợp đồng chưa ký hoặc chưa hoàn tất thanh toán.");

    public static readonly Error CannotChangePackageAfterSigning =
        Error.Conflict("MemberPackage.CannotChangePackageAfterSigning", "Chỉ có thể đổi gói tập khi hợp đồng đang ở trạng thái chờ ký.");
}
