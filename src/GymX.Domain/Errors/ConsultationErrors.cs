using GymX.Domain.Common.Models;

namespace GymX.Domain.Errors;

public static class ConsultationErrors
{
    public static readonly Error NotFound =
        Error.NotFound("Consultation.NotFound", "Không tìm thấy yêu cầu tư vấn.");

    public static readonly Error DuplicateRecentRequest =
        Error.Conflict("Consultation.DuplicateRecent", "Số điện thoại này vừa gửi yêu cầu tư vấn trong ít phút trước. Lễ tân sẽ liên hệ lại với bạn sớm nhất.");

    public static readonly Error InvalidPhoneNumber =
        Error.Validation("Consultation.InvalidPhoneNumber", "Số điện thoại phải đúng định dạng di động Việt Nam (10 chữ số, bắt đầu bằng 03, 05, 07, 08 hoặc 09).");

    public static readonly Error InvalidStatus =
        Error.Validation("Consultation.InvalidStatus", "Trạng thái xử lý yêu cầu tư vấn không hợp lệ.");

    public static readonly Error InvalidTimeSlot =
        Error.Validation("Consultation.InvalidTimeSlot", "Khung giờ liên hệ không hợp lệ.");

    public static readonly Error AppointmentInPast =
        Error.Validation("Consultation.AppointmentInPast", "Ngày giờ hẹn phải nằm trong tương lai.");

    public static readonly Error AppointmentOutsideWorkingHours =
        Error.Validation("Consultation.AppointmentOutsideWorkingHours", "Giờ hẹn phải nằm trong khung giờ mở cửa của phòng tập (05:30 – 22:30).");

    public static readonly Error CannotDeleteNonRejected =
        Error.Validation("Consultation.CannotDeleteNonRejected", "Chỉ có thể xóa lịch hẹn ở trạng thái Từ chối.");

    public static readonly Error CreateFailed =
        Error.Failure("Consultation.CreateFailed", "Không thể ghi nhận lịch hẹn tư vấn lúc này. Vui lòng thử lại.");
}
