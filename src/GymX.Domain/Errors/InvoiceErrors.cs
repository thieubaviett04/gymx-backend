using GymX.Domain.Common.Models;

namespace GymX.Domain.Errors;

public static class InvoiceErrors
{
    public static readonly Error NotFound =
        Error.NotFound("Invoice.NotFound", "Không tìm thấy hoá đơn.");

    public static readonly Error NotPending =
        Error.Conflict("Invoice.NotPending", "Hóa đơn không ở trạng thái chờ thanh toán.");

    public static readonly Error DuplicateNumber =
        Error.Conflict("Invoice.DuplicateNumber", "Không thể sinh mã số hóa đơn duy nhất. Vui lòng thử lại.");

    public static readonly Error CreateFailed =
        Error.Failure("Invoice.CreateFailed", "Không thể tạo hóa đơn thu tiền.");
}
