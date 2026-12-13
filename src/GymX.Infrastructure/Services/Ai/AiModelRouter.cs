using System.Text.RegularExpressions;
using GymX.Application.Common.Interfaces.Ai;
using GymX.Domain.Constants;

namespace GymX.Infrastructure.Services.Ai;

public sealed partial class AiModelRouter : IAiModelRouter
{
    [GeneratedRegex(@"(\+84|0)[35789][\d\s\.-]{7,10}")]
    private static partial Regex PhoneLikeRegex();

    [GeneratedRegex(
        @"(đặt\s*lịch|hẹn\s*(lịch|quầy|tư\s*vấn|gặp)|đăng\s*ký|gọi\s*lại|liên\s*hệ\s*mình|số\s*điện\s*thoại|sđt|tên\s*mình|tên\s*là|so\s*sánh|lộ\s*trình|phù\s*hợp|nên\s*chọn|tư\s*vấn|giảm\s*mỡ|giảm\s*cân|tăng\s*cơ|siết\s*cơ|người\s*mới|bắt\s*đầu|chứng\s*chỉ|hlv|huấn\s*luyện\s*viên|\bpt\b|kèm\s*1|bảo\s*lưu|chuyển\s*nhượng|hủy\s*gói)",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex StandardComplexityRegex();

    [GeneratedRegex(
        @"^(xin\s*chào|chào(\s*bạn|\s*ad|\s*gymx)?|hello|hi|hey|alo|địa\s*chỉ.*|gymx\s*ở\s*đâu.*|mấy\s*giờ\s*(mở|đóng).*|giờ\s*mở\s*cửa.*|hotline.*|số\s*hotline.*|có\s*vé\s*lẻ\s*không\??|vé\s*ngày\s*(thế\s*nào|ở\s*đâu)\??)$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex SimpleFaqRegex();

    public AiRouteDecision Route(string message, int historyCount)
    {
        var trimmed = (message ?? string.Empty).Trim();

        if (PhoneLikeRegex().IsMatch(trimmed) || StandardComplexityRegex().IsMatch(trimmed))
        {
            return new AiRouteDecision(AiRouteTier.Standard, true);
        }

        if (historyCount == 0 && trimmed.Length <= 75 && SimpleFaqRegex().IsMatch(trimmed))
        {
            return new AiRouteDecision(AiRouteTier.Lite, false);
        }

        if (historyCount >= 2 || trimmed.Length > 85)
        {
            return new AiRouteDecision(AiRouteTier.Standard, true);
        }

        return new AiRouteDecision(AiRouteTier.Lite, true);
    }
}
