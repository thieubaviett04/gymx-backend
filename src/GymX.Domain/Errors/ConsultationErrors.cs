using GymX.Domain.Common.Models;

namespace GymX.Domain.Errors;

public static class ConsultationErrors
{
    public static readonly Error NotFound =
        Error.NotFound("Consultation.NotFound", "Không tìm thấy yêu cầu tư vấn.");

    public static readonly Error DuplicateRecentRequest =
        Error.Conflict("Consultation.DuplicateRecent", "Số điện thoại này vừa gửi yêu cầu tư vấn trong ít phút trước. Lễ tân sẽ liên hệ lại với bạn sớm nhất.");

    public static readonly Error InvalidStatus =
        Error.Validation("Consultation.InvalidStatus", "Trạng thái xử lý yêu cầu tư vấn không hợp lệ.");

    public static readonly Error InvalidTimeSlot =
        Error.Validation("Consultation.InvalidTimeSlot", "Khung giờ liên hệ không hợp lệ.");
}
