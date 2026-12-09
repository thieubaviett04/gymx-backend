using GymX.Domain.Common.Models;

namespace GymX.Domain.Errors;

public static class DayTicketErrors
{
    public static readonly Error NotFound =
        Error.NotFound("DayTicket.NotFound", "Không tìm thấy vé ngày.");

    public static readonly Error AlreadyUsed =
        Error.Conflict("DayTicket.AlreadyUsed", "Vé ngày đã được sử dụng.");

    public static readonly Error AlreadyCancelled =
        Error.Conflict("DayTicket.AlreadyCancelled", "Vé ngày đã bị hủy trước đó.");

    public static readonly Error PendingPayment =
        Error.Validation("DayTicket.PendingPayment", "Vé chưa hoàn tất thanh toán, không thể check-in.");

    public static readonly Error NotPendingPayment =
        Error.Conflict("DayTicket.NotPendingPayment", "Vé này không ở trạng thái chờ thanh toán.");

    public static readonly Error Cancelled =
        Error.Validation("DayTicket.Cancelled", "Vé ngày đã bị hủy, không thể sử dụng.");

    public static readonly Error NotEffectiveYet =
        Error.Validation("DayTicket.NotEffectiveYet", "Vé ngày chưa đến ngày hiệu lực để sử dụng.");

    public static readonly Error Expired =
        Error.Validation("DayTicket.Expired", "Vé ngày đã hết hạn sử dụng.");

    public static readonly Error CannotDelete =
        Error.Conflict("DayTicket.CannotDelete", "Không thể xóa vé ngày ở trạng thái hiện tại.");

    public static readonly Error InvalidTicketType =
        Error.Validation("POS.InvalidTicketType", "Loại vé ngày không hợp lệ hoặc không còn hỗ trợ.");

    public static readonly Error InvalidQuantity =
        Error.Validation("POS.InvalidQuantity", "Số lượng vé phải từ 1 đến 100.");

    public static readonly Error InvalidTicketDate =
        Error.Validation("POS.InvalidTicketDate", "Ngày hiệu lực vé ngày không được nhỏ hơn ngày hiện tại.");

    public static readonly Error MemberRequired =
        Error.Validation("POS.MemberRequired", "Vui lòng chọn hội viên.");

    public static readonly Error InvalidAmount =
        Error.Validation("POS.InvalidAmount", "Tổng tiền thanh toán không hợp lệ.");
}
