using System.Globalization;
using System.Text.RegularExpressions;

namespace GymX.Application.Common.Utilities;

public static partial class NotificationFormatter
{
    private static readonly CultureInfo ViVnCulture = CultureInfo.GetCultureInfo("vi-VN");

    public static string Currency(decimal amount)
        => string.Format(ViVnCulture, "{0:N0} ₫", amount);

    public static string PackageLabel(string? packageName)
    {
        if (string.IsNullOrWhiteSpace(packageName))
        {
            return string.Empty;
        }

        var trimmed = packageName.Trim();
        return trimmed.StartsWith("gói ", StringComparison.OrdinalIgnoreCase)
            ? char.ToLower(trimmed[0], ViVnCulture) + trimmed[1..]
            : $"gói {trimmed}";
    }

    public static string RoleOrPosition(string? roleOrPosition)
    {
        if (string.IsNullOrWhiteSpace(roleOrPosition))
        {
            return "Nhân sự";
        }

        return roleOrPosition.Trim().ToUpperInvariant() switch
        {
            "ADMIN" => "Quản trị viên",
            "RECEPTIONIST" => "Lễ tân",
            "TRAINER" or "PT" => "Huấn luyện viên",
            "MEMBER" => "Hội viên",
            "ALL" => "Tất cả vai trò",
            _ => roleOrPosition.Trim()
        };
    }

    public static string PaymentMethod(string? method)
    {
        if (string.IsNullOrWhiteSpace(method))
        {
            return "khác";
        }

        return method.Trim().ToUpperInvariant() switch
        {
            "CASH" => "tiền mặt",
            "VIETQR" or "PAYOS" or "BANK_TRANSFER" or "TRANSFER" => "chuyển khoản VietQR",
            "CARD" or "POS_CARD" => "thẻ",
            _ => method.Trim()
        };
    }

    public static string ExpenseCategory(string? category)
    {
        if (string.IsNullOrWhiteSpace(category))
        {
            return "Chi phí khác";
        }

        return category.Trim().ToUpperInvariant() switch
        {
            "RENT" => "Thuê mặt bằng",
            "UTILITIES" => "Điện nước & Tiện ích",
            "MAINTENANCE" => "Bảo trì thiết bị",
            "EQUIPMENT" => "Mua sắm thiết bị",
            "SUPPLIES" => "Vật tư tiêu hao",
            "MARKETING" => "Marketing & Quảng cáo",
            "SALARY" => "Chi lương nhân sự",
            "OTHER" => "Chi phí khác",
            _ => category.Trim()
        };
    }

    public static string TicketType(string? ticketType)
    {
        if (string.IsNullOrWhiteSpace(ticketType))
        {
            return "nghiệp vụ";
        }

        return ticketType.Trim().ToUpperInvariant() switch
        {
            "RENEW" or "RENEWAL" => "gia hạn",
            "FREEZE" or "SUSPEND" => "bảo lưu",
            "TRANSFER" => "chuyển nhượng",
            "CANCEL" or "CANCELLATION" => "hủy hợp đồng",
            _ => ticketType.Trim().ToLowerInvariant()
        };
    }

    public static string Status(string? status)
    {
        if (string.IsNullOrWhiteSpace(status))
        {
            return "Không xác định";
        }

        return status.Trim().ToUpperInvariant() switch
        {
            "ACTIVE" => "Đang hoạt động",
            "ON_LEAVE" or "ONLEAVE" => "Nghỉ phép",
            "INACTIVE" => "Ngưng hoạt động",
            "SUSPENDED" or "FROZEN" => "Đang bảo lưu",
            "PENDING" => "Chờ xử lý",
            "APPROVED" => "Đã duyệt",
            "REJECTED" => "Từ chối",
            "CANCELLED" => "Đã hủy",
            "EXPIRED" => "Hết hạn",
            "COMPLETED" => "Hoàn thành",
            _ => status.Trim()
        };
    }

    public static string NormalizeText(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return string.Empty;
        }

        return WhitespaceRegex().Replace(value.Trim(), " ");
    }

    public static string FormatActivityContent(string? actorPrefix, string actionDescription)
    {
        var cleanAction = CompactContent(actionDescription).TrimEnd('.', '!', '?');
        if (string.IsNullOrEmpty(cleanAction))
        {
            return string.Empty;
        }

        var cleanActor = NormalizeText(actorPrefix);
        string sentence;

        if (string.IsNullOrEmpty(cleanActor))
        {
            sentence = UppercaseFirst(cleanAction);
        }
        else
        {
            var normalizedPredicate = LowercaseLeadingVerbIfNeeded(cleanAction);
            sentence = $"{cleanActor} {normalizedPredicate}";
        }

        return $"{CompactContent(sentence).TrimEnd('.', '!', '?')}.";
    }

    public static string CompactContent(string? value, int maxLength = 160)
    {
        var text = NormalizeText(value);
        if (string.IsNullOrEmpty(text))
        {
            return string.Empty;
        }

        text = LeadingActorRoleParensRegex().Replace(text, "$1");
        text = DuplicateSystemPrefixRegex().Replace(text, "Hệ thống");
        text = CodeParensRegex().Replace(text, string.Empty);
        text = ReasonParensRegex().Replace(text, " — lý do: $1");
        text = FineParensRegex().Replace(text, " — phạt $1");
        text = WaitingParensRegex().Replace(text, ", chờ $1");
        text = DateRangeParensRegex().Replace(text, " từ $1 đến $2");

        text = GenericParensRegex().Replace(text, m =>
        {
            var inner = NormalizeText(m.Groups[1].Value);
            return string.IsNullOrEmpty(inner) ? string.Empty : $", {inner}";
        });

        text = RedundantTicketCodeRegex().Replace(text, "$1 ");
        text = MultiPunctuationRegex().Replace(text, "$1");
        text = SpaceBeforePunctuationRegex().Replace(text, "$1");
        text = NormalizeText(text);

        if (text.Length > maxLength)
        {
            var cut = text[..(maxLength - 1)].TrimEnd();
            var lastSpace = cut.LastIndexOf(' ');
            if (lastSpace > maxLength / 2)
            {
                cut = cut[..lastSpace].TrimEnd(',', ';', '-', '—', ':');
            }
            text = $"{cut}…";
        }

        return text;
    }

    private static string UppercaseFirst(string text)
        => string.IsNullOrEmpty(text)
            ? text
            : char.ToUpper(text[0], ViVnCulture) + text[1..];

    private static string LowercaseLeadingVerbIfNeeded(string text)
    {
        if (text.Length < 2)
        {
            return text.ToLower(ViVnCulture);
        }
        if (char.IsUpper(text[0]) && char.IsUpper(text[1]))
        {
            return text;
        }

        return char.ToLower(text[0], ViVnCulture) + text[1..];
    }

    [GeneratedRegex(@"\s+")]
    private static partial Regex WhitespaceRegex();

    [GeneratedRegex(@"^[^()]{1,60}\s*\((Quản trị viên|Lễ tân|Huấn luyện viên|Hội viên|Nhân sự)\)", RegexOptions.IgnoreCase)]
    private static partial Regex LeadingActorRoleParensRegex();

    [GeneratedRegex(@"^Hệ thống\s+hệ thống\b", RegexOptions.IgnoreCase)]
    private static partial Regex DuplicateSystemPrefixRegex();

    [GeneratedRegex(@"\s*\((?:(?:HĐ|HD|INV|GH|BL|CN|HUY|NV|HV|TV|PT|GYM|POS|VP|HVVP|Mã\s*GD)[A-Za-z0-9\-:\s]*|[A-Z0-9]{2,8}(?:-[A-Z0-9]+)*)\)", RegexOptions.IgnoreCase)]
    private static partial Regex CodeParensRegex();

    [GeneratedRegex(@"\s*\(\s*Lý do:\s*([^)]+?)\s*\)", RegexOptions.IgnoreCase)]
    private static partial Regex ReasonParensRegex();

    [GeneratedRegex(@"\s*\(\s*Phạt\s+([^)]+?)\s*\)", RegexOptions.IgnoreCase)]
    private static partial Regex FineParensRegex();

    [GeneratedRegex(@"\s*\(\s*Chờ\s+([^)]+?)\s*\)", RegexOptions.IgnoreCase)]
    private static partial Regex WaitingParensRegex();

    [GeneratedRegex(@"\s*\(\s*(\d{2}/\d{2}/\d{4})\s*-\s*(\d{2}/\d{2}/\d{4})\s*\)")]
    private static partial Regex DateRangeParensRegex();

    [GeneratedRegex(@"\s*\(([^()]+)\)")]
    private static partial Regex GenericParensRegex();

    [GeneratedRegex(@"\b(phiếu\s+(?:gia hạn|bảo lưu|chuyển nhượng|sang nhượng|hủy(?:\s+hợp đồng)?)|hợp đồng|hóa đơn(?:\s+thu|\s+thanh toán)?|phiếu\s+(?:thu|chi)|biên bản(?:\s+vi phạm)?|vé(?:\s+ngày)?)\s+(?:GH|BL|CN|HUY|HD|INV|PC|PT|VP|HVVP|POS|VN|TK)-[A-Za-z0-9\-]+(?:\s*-\s*)?", RegexOptions.IgnoreCase)]
    private static partial Regex RedundantTicketCodeRegex();

    [GeneratedRegex(@"([,;])\s*[,;]+")]
    private static partial Regex MultiPunctuationRegex();

    [GeneratedRegex(@"\s+([.,;!?])")]
    private static partial Regex SpaceBeforePunctuationRegex();
}
