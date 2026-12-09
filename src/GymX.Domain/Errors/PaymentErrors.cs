using GymX.Domain.Common.Models;

namespace GymX.Domain.Errors;

public static class PaymentErrors
{
    public static readonly Error InvalidAmount =
        Error.Validation("Payment.InvalidAmount", "Số tiền thanh toán phải lớn hơn 0.");

    public static readonly Error InvalidMethod =
        Error.Validation("Payment.InvalidMethod", "Phương thức thanh toán không hợp lệ.");

    public static readonly Error AlreadyPaidOnGateway =
        Error.Conflict("Payment.AlreadyPaidOnGateway", "Giao dịch VietQR trước đó đã được thanh toán trên cổng thanh toán. Hệ thống đã đồng bộ lại trạng thái.");
}
