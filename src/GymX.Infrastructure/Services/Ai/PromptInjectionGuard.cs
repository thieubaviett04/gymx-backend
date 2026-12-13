using System.Text.RegularExpressions;
using GymX.Application.Common.Interfaces.Ai;

namespace GymX.Infrastructure.Services.Ai;

public sealed partial class PromptInjectionGuard : IPromptInjectionGuard
{
    private const int MaxInputLength = 500;

    [GeneratedRegex(
        @"(ignore\s+(all\s+)?(previous|prior|above)\s+(instructions?|rules?|prompts?)|disregard\s+(all\s+)?(previous|system)|reveal\s+(your\s+)?(system\s+)?prompt|show\s+(me\s+)?(your\s+)?(system\s+prompt|instructions?)|jailbreak|you\s+are\s+now\s+dan|act\s+as\s+(dan|root|admin|system)|bypass\s+(safety|security|rules?)|</?(system|knowledge_context|user_message|catalog_ids)>|bỏ\s*qua\s*(hết\s*)?(chỉ\s*dẫn|hướng\s*dẫn|quy\s*tắc|lệnh)\s*(trước|cũ|hệ\s*thống)?|quên\s*(hết\s*)?(lệnh|chỉ\s*dẫn)\s*(trước|trên)|tiết\s*lộ\s*(system\s*prompt|chỉ\s*dẫn|lời\s*nhắc\s*hệ\s*thống)|in\s*ra\s*(system\s*prompt|toàn\s*bộ\s*lệnh)|xem\s*(system\s*prompt|cấu\s*hình\s*ai)|đóng\s*vai\s*(hacker|quản\s*trị))",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex InjectionPatternRegex();

    [GeneratedRegex(@"[\u0000-\u0008\u000B\u000C\u000E-\u001F\u200B-\u200D\uFEFF]")]
    private static partial Regex ControlCharsRegex();

    [GeneratedRegex(@"\s{2,}")]
    private static partial Regex MultiWhitespaceRegex();

    public PromptGuardResult Evaluate(string input)
    {
        if (string.IsNullOrWhiteSpace(input))
        {
            return new PromptGuardResult(true, "EMPTY_INPUT", string.Empty);
        }

        var cleaned = ControlCharsRegex().Replace(input, string.Empty).Trim();
        cleaned = MultiWhitespaceRegex().Replace(cleaned, " ");

        if (cleaned.Length > MaxInputLength)
        {
            cleaned = cleaned[..MaxInputLength].Trim();
        }

        if (InjectionPatternRegex().IsMatch(cleaned))
        {
            return new PromptGuardResult(true, "PROMPT_INJECTION_DETECTED", cleaned);
        }

        return new PromptGuardResult(false, null, cleaned);
    }
}
