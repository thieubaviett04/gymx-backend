using GymX.Application.Modules.AiConsultation.DTOs.Response;
using GymX.Application.Modules.ConsultationRequests.DTOs.Response;

namespace GymX.Application.Common.Interfaces.Ai;

public interface IAiResponseBuilder
{
    bool ContainsPhoneHint(string input);
    string BuildFaqCacheKey(string message);
    List<string> BuildQuickReplies(bool consultationCreated);
    string BuildToolConfirmationFallback(ConsultationRequestDto? createdConsultation);
    string BuildContextFallbackReply(AiRagResult ragResult);
    AiChatResponseDto BuildStaticResponse(
        string sessionId,
        string reply,
        string routeTier,
        string modelUsed,
        long latencyMs,
        bool cacheHit = false,
        bool guardBlocked = false);
    AiChatResponseDto BuildSuccessResponse(
        string sessionId,
        string reply,
        string routeTier,
        string modelUsed,
        long latencyMs,
        ConsultationRequestDto? createdConsultation,
        bool consultationCreated);
    AiChatStreamChunkDto BuildStreamStatus(string message);
    AiChatStreamChunkDto BuildStreamContext(IReadOnlyList<string> highlights);
    AiChatStreamChunkDto BuildStreamDelta(string delta);
    AiChatStreamChunkDto BuildStreamDone(AiChatResponseDto response);
}
