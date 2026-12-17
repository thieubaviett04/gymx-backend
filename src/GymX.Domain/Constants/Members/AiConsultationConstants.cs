namespace GymX.Domain.Constants;

public static class AiRouteTier
{
    public const string Lite = "LITE";
    public const string Standard = "STANDARD";
    public const string LiteFallback = "LITE_FALLBACK";
    public const string Guard = "GUARD";
}

public static class AiConsultationDefaults
{
    public const int MaxHistoryTurns = 10;
    public const int MinuteRateLimit = 12;
    public const int DayRateLimit = 80;
    public const int RagTopK = 6;
    public const int FaqCacheMinutes = 30;
    public const int SessionBookingMinutes = 30;

    public const string BookedSessionKeyPrefix = "gymx:ai:booked:";
    public const string FaqCacheKeyPrefix = "gymx:ai:faq:v11:";
    public const string RateLimitMinutePrefix = "gymx:ai:rl:m:";
    public const string RateLimitDayPrefix = "gymx:ai:rl:d:";
    public const string RagCatalogCacheKey = "gymx:ai:rag:catalog:v10";
    public const string EmbeddingCacheKeyPrefix = "gymx:ai:emb:v1:";
    public const string TraceListKey = "gymx:ai:traces:v1";

    public static readonly string[] DefaultQuickReplies =
    [
        "Bảng giá các gói tập?",
        "Người mới nên chọn gói nào?",
        "Huấn luyện viên nào có chứng chỉ?",
        "Đặt lịch ghé phòng tập"
    ];

    public static readonly string[] PostBookingQuickReplies =
    [
        "Giờ mở cửa của GymX?",
        "Địa chỉ phòng tập ở đâu?"
    ];
}
