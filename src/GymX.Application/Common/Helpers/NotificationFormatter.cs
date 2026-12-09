using System.Globalization;
using System.Text.RegularExpressions;

namespace GymX.Application.Common.Helpers;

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
            "TRAINER" or "PT" => "HLV (PT)",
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
        var cleanAction = NormalizeText(actionDescription).TrimEnd('.', '!', '?');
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

        return $"{sentence}.";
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

        // Giữ nguyên từ viết tắt (PT, HLV, KPI, POS, FaceID...)
        if (char.IsUpper(text[0]) && char.IsUpper(text[1]))
        {
            return text;
        }

        return char.ToLower(text[0], ViVnCulture) + text[1..];
    }

    [GeneratedRegex(@"\s+")]
    private static partial Regex WhitespaceRegex();
}
