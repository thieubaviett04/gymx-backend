using System.Globalization;
using System.Net;
using System.Text;

namespace GymX.Application.Common.Templates;

public sealed record EmailInfoRow(
    string Label,
    string Value,
    bool Highlight = false,
    bool Monospace = false);

public static class EmailTemplates
{
    private static readonly CultureInfo ViVnCulture = CultureInfo.GetCultureInfo("vi-VN");

    private const string DefaultFooterLine = "© 2026 GymX · Email tự động, vui lòng không trả lời.";

    public static string BuildOtpEmail(
        string recipientName,
        string otpCode,
        string purposeTitle,
        string purposeDescription)
    {
        var safeName = Encode(string.IsNullOrWhiteSpace(recipientName) ? "bạn" : recipientName.Trim());
        var safeOtp = Encode(otpCode.Trim());
        var safeDesc = Encode(purposeDescription.Trim());

        var body = new StringBuilder();
        body.Append($"""
            <p style="margin: 0 0 12px 0; font-size: 14px; color: #334155; line-height: 1.6;">Xin chào <strong style="color: #0f172a; font-weight: 600;">{safeName}</strong>,</p>
            <p style="margin: 0 0 20px 0; font-size: 14px; color: #475569; line-height: 1.6;">{safeDesc}</p>
            <div style="background-color: #f8fafc; border: 1px solid #e2e8f0; border-radius: 8px; padding: 20px 16px; text-align: center; margin: 0 0 20px 0;">
              <div style="font-size: 30px; font-weight: 700; letter-spacing: 8px; color: #064343; font-family: 'SFMono-Regular', Consolas, 'Liberation Mono', Menlo, monospace; padding-left: 8px; line-height: 1.2;">{safeOtp}</div>
              <div style="font-size: 12px; color: #64748b; margin-top: 8px;">Mã có hiệu lực trong 5 phút</div>
            </div>
            <p style="margin: 0; font-size: 13px; color: #64748b; line-height: 1.6;">Không chia sẻ mã này với bất kỳ ai. Nếu bạn không thực hiện yêu cầu này, hãy bỏ qua email.</p>
            """);

        return RenderLayout(
            title: purposeTitle,
            bodyHtml: body.ToString());
    }

    public static string BuildEmployeeWelcomeEmail(
        string fullName,
        string employeeCode,
        string position,
        string email,
        string temporaryPassword)
    {
        var safeName = Encode(fullName.Trim());
        var rows = new List<EmailInfoRow>
        {
            new("Mã nhân viên", employeeCode, Monospace: true),
            new("Chức vụ", position),
            new("Email đăng nhập", email),
            new("Mật khẩu tạm", temporaryPassword, Highlight: true, Monospace: true),
        };

        var body = new StringBuilder();
        body.Append($"""
            <p style="margin: 0 0 12px 0; font-size: 14px; color: #334155; line-height: 1.6;">Xin chào <strong style="color: #0f172a; font-weight: 600;">{safeName}</strong>,</p>
            <p style="margin: 0 0 18px 0; font-size: 14px; color: #475569; line-height: 1.6;">Tài khoản nhân sự GymX của bạn đã sẵn sàng. Sử dụng thông tin bên dưới để đăng nhập:</p>
            {RenderInfoTable(rows)}
            <p style="margin: 18px 0 0 0; font-size: 13px; color: #64748b; line-height: 1.6;">Vui lòng đổi mật khẩu ngay sau lần đăng nhập đầu tiên để bảo mật tài khoản.</p>
            """);

        return RenderLayout(
            title: "Tài khoản nhân sự GymX",
            bodyHtml: body.ToString());
    }

    public static string BuildKpiAssignmentEmail(
        string fullName,
        int month,
        int year,
        string templateName,
        int? ptSessions,
        decimal targetRevenue,
        decimal bonusAmount,
        string? note)
    {
        var safeName = Encode(fullName.Trim());
        var rows = new List<EmailInfoRow>
        {
            new("Mẫu KPI", templateName),
        };

        if (ptSessions.HasValue)
        {
            rows.Add(new("Chỉ tiêu buổi PT", $"{ptSessions.Value} buổi"));
        }

        rows.Add(new("Doanh số mục tiêu", FormatVnd(targetRevenue)));
        rows.Add(new("Thưởng định mức", FormatVnd(bonusAmount), Highlight: true));

        if (!string.IsNullOrWhiteSpace(note))
        {
            rows.Add(new("Ghi chú", note.Trim()));
        }

        var title = $"Chỉ tiêu KPI tháng {month}/{year}";
        var body = new StringBuilder();
        body.Append($"""
            <p style="margin: 0 0 12px 0; font-size: 14px; color: #334155; line-height: 1.6;">Xin chào <strong style="color: #0f172a; font-weight: 600;">{safeName}</strong>,</p>
            <p style="margin: 0 0 18px 0; font-size: 14px; color: #475569; line-height: 1.6;">Chỉ tiêu KPI tháng {month}/{year} của bạn đã được cập nhật:</p>
            {RenderInfoTable(rows)}
            <p style="margin: 18px 0 0 0; font-size: 13px; color: #64748b; line-height: 1.6;">Đăng nhập hệ thống để theo dõi tiến độ hàng ngày.</p>
            """);

        return RenderLayout(
            title: title,
            bodyHtml: body.ToString());
    }

    public static string BuildContractSigningInvitationEmail(
        string recipientName,
        string documentDisplayName,
        string codeLabel,
        string contractNumber,
        string packageName,
        decimal finalTotalAmount,
        string signingUrl,
        string expiresAtDisplay,
        string? signerRoleLabel = null,
        string? organizationFooter = null)
    {
        var safeName = Encode(recipientName.Trim());
        var lowerDoc = documentDisplayName.Trim().ToLowerInvariant();
        var rows = new List<EmailInfoRow>
        {
            new(codeLabel, contractNumber, Monospace: true),
        };

        if (!string.IsNullOrWhiteSpace(signerRoleLabel))
        {
            rows.Add(new("Vai trò ký", signerRoleLabel.Trim()));
        }

        rows.Add(new("Gói tập", packageName));
        rows.Add(new("Tổng giá trị", FormatVnd(finalTotalAmount), Highlight: true));
        rows.Add(new("Hạn ký", expiresAtDisplay));

        var safeUrl = Encode(signingUrl);
        var body = new StringBuilder();
        body.Append($"""
            <p style="margin: 0 0 12px 0; font-size: 14px; color: #334155; line-height: 1.6;">Xin chào <strong style="color: #0f172a; font-weight: 600;">{safeName}</strong>,</p>
            <p style="margin: 0 0 18px 0; font-size: 14px; color: #475569; line-height: 1.6;">Vui lòng kiểm tra và ký xác nhận {Encode(lowerDoc)} cho gói tập của bạn.</p>
            {RenderInfoTable(rows)}
            <div style="margin: 24px 0 4px 0; text-align: center;">
              <a href="{safeUrl}" style="display: inline-block; background-color: #064343; color: #ffffff; text-decoration: none; padding: 11px 24px; border-radius: 6px; font-size: 14px; font-weight: 500; line-height: 1.2;">Xem và ký ngay</a>
            </div>
            """);

        return RenderLayout(
            title: $"Mời ký {lowerDoc}",
            bodyHtml: body.ToString(),
            footerLine: organizationFooter);
    }

    public static string BuildSignedContractPdfEmail(
        string recipientName,
        string documentDisplayName,
        string codeLabel,
        string contractNumber,
        string packageName,
        string signedAtDisplay,
        string documentHashSha256,
        string verifyUrl,
        string? organizationFooter = null)
    {
        var safeName = Encode(recipientName.Trim());
        var lowerDoc = documentDisplayName.Trim().ToLowerInvariant();
        var rows = new List<EmailInfoRow>
        {
            new(codeLabel, contractNumber, Monospace: true),
            new("Gói tập", packageName),
            new("Thời điểm ký", signedAtDisplay),
            new("Mã SHA-256", documentHashSha256, Monospace: true),
        };

        var safeVerifyUrl = Encode(verifyUrl);
        var body = new StringBuilder();
        body.Append($"""
            <p style="margin: 0 0 12px 0; font-size: 14px; color: #334155; line-height: 1.6;">Xin chào <strong style="color: #0f172a; font-weight: 600;">{safeName}</strong>,</p>
            <p style="margin: 0 0 18px 0; font-size: 14px; color: #475569; line-height: 1.6;">Bạn đã hoàn tất ký {Encode(lowerDoc)}. Bản PDF chính thức được đính kèm trong email này để lưu trữ.</p>
            {RenderInfoTable(rows)}
            <div style="margin: 24px 0 4px 0; text-align: center;">
              <a href="{safeVerifyUrl}" style="display: inline-block; background-color: #064343; color: #ffffff; text-decoration: none; padding: 10px 22px; border-radius: 6px; font-size: 13.5px; font-weight: 500; line-height: 1.2;">Kiểm tra tính nguyên vẹn PDF</a>
            </div>
            """);

        return RenderLayout(
            title: $"Đã ký {lowerDoc}",
            bodyHtml: body.ToString(),
            footerLine: organizationFooter);
    }

    public static string BuildConsultationStatusEmail(
        string recipientName,
        bool isConfirmed,
        string requestCode,
        string? appointmentDisplay,
        string? packageName,
        string? trainerName,
        string address,
        string hotline,
        string? organizationFooter = null)
    {
        var safeName = Encode(recipientName.Trim());
        var rows = new List<EmailInfoRow>
        {
            new("Mã lịch hẹn", requestCode, Monospace: true),
        };

        if (!string.IsNullOrWhiteSpace(appointmentDisplay))
        {
            rows.Add(new("Thời gian", appointmentDisplay, Highlight: true));
        }

        if (!string.IsNullOrWhiteSpace(packageName))
        {
            rows.Add(new("Gói tập quan tâm", packageName));
        }

        if (!string.IsNullOrWhiteSpace(trainerName))
        {
            rows.Add(new("Huấn luyện viên", trainerName));
        }

        if (!string.IsNullOrWhiteSpace(address))
        {
            rows.Add(new("Địa điểm", address));
        }

        var title = isConfirmed ? "Xác nhận lịch hẹn tư vấn" : "Cập nhật lịch hẹn tư vấn";
        var intro = isConfirmed
            ? "Lịch hẹn tư vấn của bạn tại GymX đã được xác nhận với thông tin bên dưới:"
            : "Rất tiếc khung giờ bạn chọn hiện chưa sắp xếp được. Vui lòng đặt lại lịch khác hoặc liên hệ trực tiếp để được hỗ trợ:";
        var hint = isConfirmed
            ? $"Cần đổi giờ hẹn? Liên hệ hotline <strong style=\"color: #0f172a; font-weight: 600;\">{Encode(hotline)}</strong> trước giờ hẹn."
            : $"Hotline hỗ trợ đặt lại lịch: <strong style=\"color: #0f172a; font-weight: 600;\">{Encode(hotline)}</strong>.";

        var body = new StringBuilder();
        body.Append($"""
            <p style="margin: 0 0 12px 0; font-size: 14px; color: #334155; line-height: 1.6;">Xin chào <strong style="color: #0f172a; font-weight: 600;">{safeName}</strong>,</p>
            <p style="margin: 0 0 18px 0; font-size: 14px; color: #475569; line-height: 1.6;">{intro}</p>
            {RenderInfoTable(rows)}
            <p style="margin: 18px 0 0 0; font-size: 13px; color: #64748b; line-height: 1.6;">{hint}</p>
            """);

        return RenderLayout(
            title: title,
            bodyHtml: body.ToString(),
            footerLine: organizationFooter);
    }

    private static string RenderLayout(string title, string bodyHtml, string? footerLine = null)
    {
        var safeTitle = Encode(title.Trim());
        var safeFooter = Encode(string.IsNullOrWhiteSpace(footerLine) ? DefaultFooterLine : footerLine.Trim());

        return $"""
            <!DOCTYPE html>
            <html lang="vi">
            <head>
              <meta charset="UTF-8">
              <meta name="viewport" content="width=device-width, initial-scale=1.0">
              <title>{safeTitle}</title>
            </head>
            <body style="margin: 0; padding: 0; background-color: #f6f8fa; font-family: -apple-system, BlinkMacSystemFont, 'Segoe UI', Roboto, Helvetica, Arial, sans-serif; color: #0f172a; -webkit-font-smoothing: antialiased;">
              <table role="presentation" border="0" cellpadding="0" cellspacing="0" width="100%" style="background-color: #f6f8fa; padding: 32px 16px;">
                <tr>
                  <td align="center">
                    <table role="presentation" border="0" cellpadding="0" cellspacing="0" width="100%" style="max-width: 540px; background-color: #ffffff; border: 1px solid #e2e8f0; border-radius: 10px;">
                      <tr>
                        <td align="center" style="padding: 24px 32px 18px 32px; border-bottom: 1px solid #f1f5f9;">
                          <table role="presentation" border="0" cellpadding="0" cellspacing="0" style="margin: 0 auto;">
                            <tr>
                              <td style="font-size: 18px; font-weight: 800; letter-spacing: 0.6px; color: #000000; line-height: 1; padding-right: 7px; vertical-align: middle;">GYM</td>
                              <td style="background-color: #064343; color: #ffffff; font-size: 17px; font-weight: 800; width: 26px; height: 26px; text-align: center; vertical-align: middle; line-height: 26px;">X</td>
                            </tr>
                          </table>
                        </td>
                      </tr>
                      <tr>
                        <td style="padding: 26px 32px 28px 32px;">
                          <h1 style="margin: 0 0 16px 0; font-size: 18px; font-weight: 700; color: #0f172a; line-height: 1.35; letter-spacing: -0.01em;">{safeTitle}</h1>
                          {bodyHtml}
                        </td>
                      </tr>
                      <tr>
                        <td align="center" style="padding: 16px 32px; background-color: #f8fafc; border-top: 1px solid #f1f5f9; border-radius: 0 0 10px 10px;">
                          <p style="margin: 0; font-size: 12px; color: #94a3b8; line-height: 1.5; text-align: center;">{safeFooter}</p>
                        </td>
                      </tr>
                    </table>
                  </td>
                </tr>
              </table>
            </body>
            </html>
            """;
    }

    private static string RenderInfoTable(IReadOnlyList<EmailInfoRow> rows)
    {
        if (rows.Count == 0)
        {
            return string.Empty;
        }

        var sb = new StringBuilder();
        sb.Append("""<table role="presentation" border="0" cellpadding="0" cellspacing="0" width="100%" style="background-color: #f8fafc; border: 1px solid #e2e8f0; border-radius: 8px;">""");

        for (var i = 0; i < rows.Count; i++)
        {
            var row = rows[i];
            var borderStyle = i < rows.Count - 1 ? "border-bottom: 1px solid #edf2f7;" : string.Empty;
            var valueColor = row.Highlight ? "#064343" : "#0f172a";
            var valueWeight = row.Highlight ? "600" : "500";
            var valueFont = row.Monospace
                ? "font-family: 'SFMono-Regular', Consolas, 'Liberation Mono', Menlo, monospace; font-size: 13px; word-break: break-all;"
                : "font-size: 13.5px;";

            sb.Append($"""
                <tr>
                  <td style="padding: 10px 16px; {borderStyle} font-size: 13px; color: #64748b; width: 38%; vertical-align: top;">{Encode(row.Label)}</td>
                  <td style="padding: 10px 16px; {borderStyle} {valueFont} color: {valueColor}; font-weight: {valueWeight}; text-align: right; vertical-align: top;">{Encode(row.Value)}</td>
                </tr>
                """);
        }

        sb.Append("</table>");
        return sb.ToString();
    }

    private static string FormatVnd(decimal amount)
        => string.Format(ViVnCulture, "{0:N0} ₫", amount);

    private static string Encode(string? value)
        => WebUtility.HtmlEncode(value ?? string.Empty);
}
