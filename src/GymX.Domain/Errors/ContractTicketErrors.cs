using GymX.Domain.Common.Models;

namespace GymX.Domain.Errors;

public static class ContractTicketErrors
{
    public static readonly Error InvalidType =
        Error.Validation("ContractTicket.InvalidType", "Loại phiếu nghiệp vụ không hợp lệ.");

    public static readonly Error NotPendingPayment =
        Error.Conflict("ContractTicket.NotPendingPayment", "Chỉ có thể thanh toán phiếu đang ở trạng thái chờ thanh toán.");

    public static readonly Error NoPendingInvoice =
        Error.Validation("ContractTicket.NoPendingInvoice", "Phiếu này không có hóa đơn chờ thanh toán.");

    public static readonly Error RenewalNotFound =
        Error.NotFound("RenewalTicket.NotFound", "Không tìm thấy phiếu gia hạn.");

    public static readonly Error RenewalAlreadyCancelled =
        Error.Conflict("RenewalTicket.AlreadyCancelled", "Phiếu gia hạn đã hủy.");

    public static readonly Error RenewalCancelled =
        Error.Conflict("RenewalTicket.Cancelled", "Không thể sửa phiếu gia hạn đã hủy.");

    public static readonly Error RenewalUpdateFailed =
        Error.Failure("RenewalTicket.UpdateFailed", "Không thể cập nhật phiếu gia hạn.");

    public static readonly Error RenewalCancelFailed =
        Error.Failure("RenewalTicket.CancelFailed", "Không thể hủy phiếu gia hạn.");

    public static readonly Error FreezeNotFound =
        Error.NotFound("FreezeTicket.NotFound", "Không tìm thấy phiếu bảo lưu.");

    public static readonly Error FreezeAlreadyCancelled =
        Error.Conflict("FreezeTicket.AlreadyCancelled", "Phiếu bảo lưu đã hủy.");

    public static readonly Error FreezeCancelled =
        Error.Conflict("FreezeTicket.Cancelled", "Không thể sửa phiếu bảo lưu đã hủy.");

    public static readonly Error FreezeNotCancelled =
        Error.Conflict("FreezeTicket.NotCancelled", "Chỉ có thể xóa phiếu bảo lưu đã hủy.");

    public static readonly Error FreezeUpdateFailed =
        Error.Failure("FreezeTicket.UpdateFailed", "Không thể cập nhật phiếu bảo lưu.");

    public static readonly Error FreezeCancelFailed =
        Error.Failure("FreezeTicket.CancelFailed", "Không thể hủy phiếu bảo lưu.");

    public static readonly Error TransferNotFound =
        Error.NotFound("TransferTicket.NotFound", "Không tìm thấy phiếu sang nhượng.");

    public static readonly Error TransferAlreadyCancelled =
        Error.Conflict("TransferTicket.AlreadyCancelled", "Phiếu sang nhượng đã hủy.");

    public static readonly Error TransferCancelled =
        Error.Conflict("TransferTicket.Cancelled", "Không thể sửa phiếu sang nhượng đã hủy.");

    public static readonly Error TransferUpdateFailed =
        Error.Failure("TransferTicket.UpdateFailed", "Không thể cập nhật phiếu sang nhượng.");

    public static readonly Error TransferCancelFailed =
        Error.Failure("TransferTicket.CancelFailed", "Không thể hủy phiếu sang nhượng.");

    public static readonly Error CancellationNotFound =
        Error.NotFound("CancellationTicket.NotFound", "Không tìm thấy phiếu hủy.");

    public static readonly Error CancellationAlreadyRevoked =
        Error.Conflict("CancellationTicket.AlreadyRevoked", "Phiếu hủy đã được thu hồi.");

    public static readonly Error CancellationPendingAlreadyExists =
        Error.Conflict("CancellationTicket.PendingAlreadyExists", "Hợp đồng này đã có phiếu hủy đang chờ thanh toán phí hủy.");

    public static readonly Error CancellationRevoked =
        Error.Conflict("CancellationTicket.Revoked", "Không thể sửa phiếu hủy đã thu hồi.");

    public static readonly Error CancellationNotRevoked =
        Error.Conflict("CancellationTicket.NotRevoked", "Chỉ có thể xóa phiếu hủy đã thu hồi.");

    public static readonly Error CancellationInvalidAmount =
        Error.Validation("Cancellation.InvalidAmount", "Phí hủy và số tiền hoàn không được âm.");

    public static readonly Error CancellationRefundExceedsPaid =
        Error.Validation("Cancellation.RefundExceedsPaid", "Số tiền hoàn không được vượt quá tổng đã thu.");

    public static readonly Error CancellationPendingSignatureFeeNotAllowed =
        Error.Validation(
            "Cancellation.InvalidAmount",
            "Hợp đồng đang chờ ký chưa phát sinh hiệu lực, không thể thu phí hủy hoặc hoàn tiền.");

    public static Error CancellationRefundExceedsNetPaid(decimal maxRefundable) =>
        Error.Validation(
            "Cancellation.RefundExceedsPaid",
            $"Số tiền hoàn trả không được vượt quá tổng đã thu sau khi trừ phí hủy ({maxRefundable:N0} đ).");

    public static readonly Error CannotCancelTerminalPackage =
        Error.Conflict(
            "MemberPackage.InvalidStatus",
            "Hợp đồng đã hủy, đã sang nhượng hoặc đang bị khóa.");

    public static readonly Error CancellationCreateFailed =
        Error.Failure("Cancellation.CreateFailed", "Không thể tạo phiếu hủy.");

    public static readonly Error CancellationUpdateFailed =
        Error.Failure("Cancellation.UpdateFailed", "Không thể cập nhật phiếu hủy.");

    public static readonly Error CancellationRevokeFailed =
        Error.Failure("Cancellation.RevokeFailed", "Không thể thu hồi phiếu hủy.");

    public static readonly Error NoPackageAvailableToRenew =
        Error.NotFound("MemberPackage.NotFound", "Hội viên chưa có gói tập nào để gia hạn.");

    public static readonly Error CannotModifyRenewalOnInactivePackage =
        Error.Conflict("MemberPackage.InvalidStatus", "Không thể sửa phiếu gia hạn trên hợp đồng đã hủy hoặc đã sang nhượng.");

    public static readonly Error CannotCancelRenewalOnInactivePackage =
        Error.Conflict("MemberPackage.InvalidStatus", "Không thể hủy phiếu gia hạn trên hợp đồng đã hủy hoặc đã sang nhượng.");

    public static readonly Error SourcePackageNotFoundForTransfer =
        Error.NotFound("MemberPackage.NotFound", "Không tìm thấy gói tập của hội viên chuyển nhượng.");

    public static readonly Error SourcePackageNotActiveForTransfer =
        Error.Conflict("MemberPackage.NotActive", "Chỉ có thể chuyển nhượng gói tập đang trong trạng thái hiệu lực.");

    public static readonly Error FutureTransferDateNotAllowed =
        Error.Validation(
            "MemberPackage.FutureTransferDateNotAllowed",
            "Ngày tạo phiếu sang nhượng không được lớn hơn ngày hiện tại. Vui lòng chọn ngày bắt đầu mới nếu muốn hẹn ngày hiệu lực cho bên nhận.");

    public static Error NoRemainingDaysToTransfer(DateOnly transferDate, DateOnly endDate) =>
        Error.Validation(
            "MemberPackage.NoRemainingDaysToTransfer",
            $"Ngày tạo phiếu sang nhượng ({transferDate:dd/MM/yyyy}) phải trước hạn kết thúc hợp đồng ({endDate:dd/MM/yyyy}) để còn ít nhất 1 ngày hiệu lực.");

    public static Error DuplicateTargetPackageOverlap(DateOnly overlapEndDate, bool isPtPackage) =>
        Error.Conflict(
            "MemberPackage.DuplicateTargetPackage",
            isPtPackage
                ? $"Hội viên nhận đang có hợp đồng cùng gói PT với cùng huấn luyện viên còn hiệu lực đến {overlapEndDate:dd/MM/yyyy}. Vui lòng chọn nối tiếp hợp đồng hoặc đổi huấn luyện viên phụ trách."
                : $"Hội viên nhận đang có hợp đồng cùng gói còn hiệu lực đến {overlapEndDate:dd/MM/yyyy}. Vui lòng chọn nối tiếp hợp đồng.");
}
