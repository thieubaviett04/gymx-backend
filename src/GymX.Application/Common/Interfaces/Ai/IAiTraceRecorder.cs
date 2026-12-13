namespace GymX.Application.Common.Interfaces.Ai;

public sealed record AiChatTraceEntry(
    DateTime TimestampUtc,
    string SessionId,
    string MaskedIp,
    string RouteTier,
    string ModelUsed,
    bool CacheHit,
    bool GuardBlocked,
    string? GuardReason,
    double RagTopScore,
    bool ToolCalled,
    bool ConsultationCreated,
    int InputTokens,
    int OutputTokens,
    long LatencyMs,
    string Status,
    string UserPreview,
    string? ErrorReason = null);

public interface IAiTraceRecorder
{
    Task RecordAsync(AiChatTraceEntry entry, CancellationToken cancellationToken = default);
    string MaskSensitiveText(string input);
}
