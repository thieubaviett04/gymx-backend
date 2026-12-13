using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using GymX.Application.Common.Interfaces.Ai;
using GymX.Application.Modules.AiConsultation.DTOs.Response;
using GymX.Application.Modules.ConsultationRequests.DTOs.Response;
using GymX.Domain.Constants;

namespace GymX.Infrastructure.Services.Ai;

public sealed partial class AiResponseBuilder : IAiResponseBuilder
{
    [GeneratedRegex(@"(\+84|0)[35789][\d\s\.-]{7,10}")]
    private static partial Regex PhoneHintRegex();

    [GeneratedRegex(@"\s+")]
    private static partial Regex MultiSpaceRegex();

    public bool ContainsPhoneHint(string input) => PhoneHintRegex().IsMatch(input);

    public string BuildFaqCacheKey(string message)
    {
        var normalized = MultiSpaceRegex().Replace(message.Trim().ToLowerInvariant(), " ");
        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(normalized))).ToLowerInvariant();
        return $"{AiConsultationDefaults.FaqCacheKeyPrefix}{hash}";
    }

    public List<string> BuildQuickReplies(bool consultationCreated) =>
        consultationCreated
            ? [.. AiConsultationDefaults.PostBookingQuickReplies]
            : [.. AiConsultationDefaults.DefaultQuickReplies];

    public string BuildToolConfirmationFallback(ConsultationRequestDto? createdConsultation) =>
        createdConsultation is not null
            ? $"Đã ghi nhận lịch hẹn tư vấn ({createdConsultation.RequestCode}) cho {createdConsultation.FullName}. Lễ tân GymX sẽ liên hệ qua số {createdConsultation.PhoneNumber} trong thời gian sớm nhất."
            : "Thông tin số điện thoại chưa hợp lệ hoặc vừa được gửi gần đây. Bạn kiểm tra lại SĐT di động 10 số (VD: 0912345678) giúp mình nhé.";

    public string BuildContextFallbackReply(AiRagResult ragResult)
    {
        var builder = new StringBuilder();
        var highlightChunks = ragResult.TopChunks.Take(2).ToList();
        if (highlightChunks.Count > 0)
        {
            builder.AppendLine("Thông tin nhanh từ hệ thống GymX:");
            foreach (var chunk in highlightChunks)
            {
                builder.AppendLine($"• {chunk.Title}: {chunk.Content}");
            }
            builder.AppendLine();
        }

        builder.Append("Bạn có thể để lại SĐT tại trang Đặt lịch (/contact) hoặc gọi trực tiếp hotline 0334841260 (47 Nguyễn Đức Cảnh, Tương Mai, Hà Nội · 05:30 – 22:30) để lễ tân hỗ trợ ngay nhé.");
        return builder.ToString();
    }

    public AiChatResponseDto BuildStaticResponse(
        string sessionId,
        string reply,
        string routeTier,
        string modelUsed,
        long latencyMs,
        bool cacheHit = false,
        bool guardBlocked = false) =>
        new()
        {
            SessionId = sessionId,
            Reply = reply,
            QuickReplies = [.. AiConsultationDefaults.DefaultQuickReplies],
            Meta = new AiChatMetaDto
            {
                RouteTier = routeTier,
                ModelUsed = modelUsed,
                CacheHit = cacheHit,
                GuardBlocked = guardBlocked,
                LatencyMs = latencyMs
            }
        };

    public AiChatResponseDto BuildSuccessResponse(
        string sessionId,
        string reply,
        string routeTier,
        string modelUsed,
        long latencyMs,
        ConsultationRequestDto? createdConsultation,
        bool consultationCreated) =>
        new()
        {
            SessionId = sessionId,
            Reply = reply,
            QuickReplies = BuildQuickReplies(consultationCreated),
            CreatedConsultation = createdConsultation,
            Meta = new AiChatMetaDto
            {
                RouteTier = routeTier,
                ModelUsed = modelUsed,
                LatencyMs = latencyMs
            }
        };

    public AiChatStreamChunkDto BuildStreamStatus(string message) =>
        new()
        {
            Type = "status",
            Message = message
        };

    public AiChatStreamChunkDto BuildStreamContext(IReadOnlyList<string> highlights) =>
        new()
        {
            Type = "context",
            Highlights = [.. highlights]
        };

    public AiChatStreamChunkDto BuildStreamDelta(string delta) =>
        new()
        {
            Type = "delta",
            Delta = delta
        };

    public AiChatStreamChunkDto BuildStreamDone(AiChatResponseDto response) =>
        new()
        {
            Type = "done",
            Response = response
        };
}
