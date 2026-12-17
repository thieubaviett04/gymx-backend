using System.Globalization;
using System.Net;
using GymX.Application.Common.Interfaces;
using GymX.Application.Modules.ConsultationRequests.DTOs.Response;
using GymX.Domain.Constants;
using GymX.Infrastructure.Options;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace GymX.Infrastructure.Services;

public sealed class ConsultationEmailNotificationService(
    IEmailService emailService,
    IOptions<DigitalSigningOptions> options,
    ILogger<ConsultationEmailNotificationService> logger)
    : IConsultationEmailNotificationService
{
    private static readonly CultureInfo VietnamCulture = new("vi-VN");
    private readonly DigitalSigningOptions _options = options.Value;

    public async Task<bool> SendStatusNotificationAsync(
        ConsultationRequestDto consultation,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(consultation.Email))
        {
            return false;
        }

        var normalizedStatus = ConsultationStatus.Normalize(consultation.Status);
        if (normalizedStatus != ConsultationStatus.Confirmed && normalizedStatus != ConsultationStatus.Rejected)
        {
            return false;
        }

        var isConfirmed = normalizedStatus == ConsultationStatus.Confirmed;
        var subject = isConfirmed
            ? $"[GymX] Xác nhận lịch hẹn tư vấn {consultation.RequestCode}"
            : $"[GymX] Thông báo về lịch hẹn tư vấn {consultation.RequestCode}";

        var htmlBody = BuildHtmlBody(consultation, isConfirmed);

        try
        {
            return await emailService.SendEmailAsync(
                consultation.Email.Trim(),
                subject,
                htmlBody,
                cancellationToken);
        }
        catch (Exception ex)
        {
            logger.LogWarning(
                ex,
                "Failed to send consultation status email for {RequestCode} to {Email}.",
                consultation.RequestCode,
                consultation.Email);
            return false;
        }
    }

    private string BuildHtmlBody(ConsultationRequestDto consultation, bool isConfirmed)
    {
        var encodedName = WebUtility.HtmlEncode(consultation.FullName);
        var encodedCode = WebUtility.HtmlEncode(consultation.RequestCode);
        var encodedAddress = WebUtility.HtmlEncode(_options.OrganizationAddress);
        var encodedHotline = WebUtility.HtmlEncode(_options.OrganizationHotline);
        var encodedOrgName = WebUtility.HtmlEncode(_options.OrganizationName);

        var appointmentRow = consultation.AppointmentAt.HasValue
            ? $"<tr><td style=\"padding: 8px; border: 1px solid #e2e8f0; color: #475569;\">Ngày giờ hẹn</td><td style=\"padding: 8px; border: 1px solid #e2e8f0; font-weight: bold; color: #064343;\">{consultation.AppointmentAt.Value.AddHours(7).ToString("HH:mm · dd/MM/yyyy", VietnamCulture)}</td></tr>"
            : string.Empty;

        var packageRow = !string.IsNullOrWhiteSpace(consultation.InterestedPackageName)
            ? $"<tr><td style=\"padding: 8px; border: 1px solid #e2e8f0; color: #475569;\">Gói tập quan tâm</td><td style=\"padding: 8px; border: 1px solid #e2e8f0;\">{WebUtility.HtmlEncode(consultation.InterestedPackageName)}</td></tr>"
            : string.Empty;

        var trainerRow = !string.IsNullOrWhiteSpace(consultation.InterestedTrainerName)
            ? $"<tr><td style=\"padding: 8px; border: 1px solid #e2e8f0; color: #475569;\">Huấn luyện viên</td><td style=\"padding: 8px; border: 1px solid #e2e8f0;\">{WebUtility.HtmlEncode(consultation.InterestedTrainerName)}</td></tr>"
            : string.Empty;

        var subtitle = isConfirmed
            ? "Xác nhận lịch hẹn tư vấn tại quầy"
            : "Thông báo cập nhật lịch hẹn tư vấn";

        var introText = isConfirmed
            ? "Lịch hẹn tư vấn của bạn tại <strong>GymX Training Club</strong> đã được lễ tân xác nhận. Đội ngũ GymX rất mong được đón tiếp bạn đúng giờ với thông tin dưới đây:"
            : "Rất tiếc lịch hẹn tư vấn của bạn hiện chưa thể sắp xếp vào khung giờ đã chọn. Bạn có thể đặt lại khung giờ khác trên website hoặc liên hệ trực tiếp hotline để lễ tân hỗ trợ nhanh nhất:";

        var footerHint = isConfirmed
            ? $"Nếu bạn cần thay đổi giờ hẹn, vui lòng liên hệ hotline <strong>{encodedHotline}</strong> trước giờ hẹn để lễ tân hỗ trợ sắp xếp lại."
            : $"Hotline hỗ trợ đặt lại lịch: <strong>{encodedHotline}</strong> (mở cửa 05:30 – 22:30 hàng ngày).";

        return $"""
            <div style="font-family: Arial, Helvetica, sans-serif; max-width: 620px; margin: 0 auto; color: #0f172a; line-height: 1.6;">
              <div style="background: #064343; color: #ffffff; padding: 20px 24px; border-radius: 10px 10px 0 0;">
                <h2 style="margin: 0; font-size: 20px;">GYMX TRAINING CLUB</h2>
                <p style="margin: 4px 0 0; font-size: 13px; opacity: 0.9;">{subtitle}</p>
              </div>
              <div style="border: 1px solid #e2e8f0; border-top: none; padding: 24px; border-radius: 0 0 10px 10px; background: #ffffff;">
                <p>Xin chào <strong>{encodedName}</strong>,</p>
                <p>{introText}</p>
                <table style="width: 100%; border-collapse: collapse; margin: 16px 0; font-size: 14px;">
                  <tr><td style="padding: 8px; border: 1px solid #e2e8f0; color: #475569;">Mã lịch hẹn</td><td style="padding: 8px; border: 1px solid #e2e8f0; font-weight: bold;">{encodedCode}</td></tr>
                  {appointmentRow}
                  {packageRow}
                  {trainerRow}
                  <tr><td style="padding: 8px; border: 1px solid #e2e8f0; color: #475569;">Địa điểm</td><td style="padding: 8px; border: 1px solid #e2e8f0;">{encodedAddress}</td></tr>
                </table>
                <p style="font-size: 13.5px; color: #334155;">{footerHint}</p>
                <hr style="border: none; border-top: 1px solid #e2e8f0; margin: 20px 0;"/>
                <p style="font-size: 12px; color: #64748b; margin: 0;">{encodedOrgName} · {encodedAddress} · Hotline: {encodedHotline}</p>
              </div>
            </div>
            """;
    }
}
