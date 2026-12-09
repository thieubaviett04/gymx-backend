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

    public static readonly Error CancellationRevoked =
        Error.Conflict("CancellationTicket.Revoked", "Không thể sửa phiếu hủy đã thu hồi.");

    public static readonly Error CancellationNotRevoked =
        Error.Conflict("CancellationTicket.NotRevoked", "Chỉ có thể xóa phiếu hủy đã thu hồi.");

    public static readonly Error CancellationInvalidAmount =
        Error.Validation("Cancellation.InvalidAmount", "Phí hủy và số tiền hoàn không được âm.");

    public static readonly Error CancellationRefundExceedsPaid =
        Error.Validation("Cancellation.RefundExceedsPaid", "Số tiền hoàn không được vượt quá tổng đã thu.");

    public static readonly Error CancellationCreateFailed =
        Error.Failure("Cancellation.CreateFailed", "Không thể tạo phiếu hủy.");

    public static readonly Error CancellationUpdateFailed =
        Error.Failure("Cancellation.UpdateFailed", "Không thể cập nhật phiếu hủy.");

    public static readonly Error CancellationRevokeFailed =
        Error.Failure("Cancellation.RevokeFailed", "Không thể thu hồi phiếu hủy.");
}
