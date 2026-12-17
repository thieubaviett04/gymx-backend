using GymX.Application.Common.Interfaces.Ai;
using GymX.Application.Modules.AiConsultation.DTOs.Request;
using GymX.Application.Modules.AiConsultation.DTOs.Response;
using GymX.Domain.Constants;

namespace GymX.Infrastructure.Services.Ai;

public sealed class AiConsultationContextCoordinator(
    IAiCacheStore cacheStore,
    IAiRateLimiter rateLimiter,
    IPromptInjectionGuard promptInjectionGuard,
    IAiKnowledgeRetriever knowledgeRetriever,
    IAiModelRouter modelRouter,
    IAiSystemPromptBuilder systemPromptBuilder,
    IAiResponseBuilder responseBuilder,
    IAiTraceRecorder traceRecorder)
{
    private const string RateLimitedReply =
        "Bạn đang gửi tin nhắn hơi nhanh. Vui lòng đợi một lát rồi hỏi tiếp, hoặc để lại thông tin tại trang Đặt lịch (/contact) hay gọi hotline 0334841260 nhé.";

    private const string GuardBlockedReply =
        "Mình chỉ hỗ trợ tư vấn gói tập, huấn luyện viên và đặt lịch ghé quầy tại GymX Training Club. Bạn đang quan tâm mục tiêu tập luyện nào để mình gợi ý nhanh nhé?";

    public string NormalizeSessionId(string sessionId) =>
        string.IsNullOrWhiteSpace(sessionId) ? Guid.NewGuid().ToString("N")[..12] : sessionId.Trim();

    public string WrapUserMessage(string cleanMessage) =>
        $"<user_message>\n{cleanMessage}\n</user_message>";

    public async Task<(string? SanitizedMessage, AiChatResponseDto? BlockedResponse)> EvaluateAccessAsync(
        string sessionId,
        string rawMessage,
        string clientIp,
        long elapsedMs,
        AiConsultationTraceState traceState,
        CancellationToken cancellationToken)
    {
        if (await rateLimiter.IsLimitExceededAsync(clientIp, cancellationToken))
        {
            traceState.Status = "RATE_LIMITED";
            return (null, responseBuilder.BuildStaticResponse(
                sessionId,
                RateLimitedReply,
                AiRouteTier.Guard,
                "rate-limit",
                elapsedMs));
        }

        var guardResult = promptInjectionGuard.Evaluate(rawMessage);
        if (guardResult.IsBlocked)
        {
            traceState.GuardBlocked = true;
            traceState.GuardReason = guardResult.BlockReason;
            traceState.Status = "GUARD_BLOCKED";
            return (null, responseBuilder.BuildStaticResponse(
                sessionId,
                GuardBlockedReply,
                AiRouteTier.Guard,
                "guard",
                elapsedMs,
                guardBlocked: true));
        }

        return (guardResult.SanitizedInput, null);
    }

    public async Task<PreparedAiTurnContext> PrepareTurnAsync(
        string sessionId,
        string cleanMessage,
        IReadOnlyList<AiChatHistoryItemPayload> history,
        AiConsultationTraceState traceState,
        CancellationToken cancellationToken)
    {
        var recentHistory = (history ?? [])
            .Where(item => !string.IsNullOrWhiteSpace(item.Text))
            .TakeLast(AiConsultationDefaults.MaxHistoryTurns)
            .Select(item => new GeminiHistoryTurn(item.Role, item.Text.Trim()))
            .ToList();

        var alreadyBooked = await cacheStore.GetAsync<bool>(
            $"{AiConsultationDefaults.BookedSessionKeyPrefix}{sessionId}",
            cancellationToken);
        var decision = modelRouter.Route(cleanMessage, recentHistory.Count);
        traceState.RouteTier = decision.RouteTier;

        var canUseFaqCache = recentHistory.Count == 0
            && !responseBuilder.ContainsPhoneHint(cleanMessage)
            && !decision.EnableToolCalling;

        string? cachedReply = null;
        if (canUseFaqCache)
        {
            cachedReply = await cacheStore.GetAsync<string>(
                responseBuilder.BuildFaqCacheKey(cleanMessage),
                cancellationToken);
            if (!string.IsNullOrWhiteSpace(cachedReply))
            {
                traceState.CacheHit = true;
                traceState.ModelUsed = "redis-faq-cache";
                traceState.Status = "CACHE_HIT";
            }
        }

        return new PreparedAiTurnContext(
            cleanMessage,
            recentHistory,
            alreadyBooked,
            decision.EnableToolCalling && !alreadyBooked,
            canUseFaqCache,
            cachedReply);
    }

    public async Task<ResolvedAiPromptContext> ResolvePromptContextAsync(
        PreparedAiTurnContext turnContext,
        AiConsultationTraceState traceState,
        CancellationToken cancellationToken)
    {
        var ragResult = await knowledgeRetriever.RetrieveAsync(turnContext.CleanMessage, AiConsultationDefaults.RagTopK, cancellationToken);
        traceState.RagTopScore = ragResult.TopScore;

        var highlightTitles = ragResult.TopChunks
            .Select(chunk => chunk.Title)
            .Where(title => !string.IsNullOrWhiteSpace(title))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Take(3)
            .ToList();

        var systemPrompt = systemPromptBuilder.BuildSystemPrompt(ragResult, turnContext.AllowTool, turnContext.AlreadyBooked);
        return new ResolvedAiPromptContext(ragResult, systemPrompt, highlightTitles);
    }

    public async Task SaveFaqCacheIfEligibleAsync(
        PreparedAiTurnContext turnContext,
        bool toolCalled,
        string finalReply,
        CancellationToken cancellationToken)
    {
        if (turnContext.CanUseFaqCache && !toolCalled)
        {
            await cacheStore.SetAsync(
                responseBuilder.BuildFaqCacheKey(turnContext.CleanMessage),
                finalReply,
                TimeSpan.FromMinutes(AiConsultationDefaults.FaqCacheMinutes),
                cancellationToken);
        }
    }

    public Task RecordTraceAsync(
        string sessionId,
        string clientIp,
        string rawMessage,
        long elapsedMs,
        AiConsultationTraceState traceState) =>
        traceRecorder.RecordAsync(
            new AiChatTraceEntry(
                DateTime.UtcNow,
                sessionId,
                traceRecorder.MaskSensitiveText(clientIp),
                traceState.RouteTier,
                traceState.ModelUsed,
                traceState.CacheHit,
                traceState.GuardBlocked,
                traceState.GuardReason,
                traceState.RagTopScore,
                traceState.ToolCalled,
                traceState.ConsultationCreated,
                traceState.InputTokens,
                traceState.OutputTokens,
                elapsedMs,
                traceState.Status,
                traceRecorder.MaskSensitiveText(rawMessage),
                traceState.ErrorReason),
            CancellationToken.None);
}

public sealed class AiConsultationTraceState
{
    public string RouteTier { get; set; } = AiRouteTier.Lite;
    public string ModelUsed { get; set; } = "none";
    public bool CacheHit { get; set; }
    public bool GuardBlocked { get; set; }
    public string? GuardReason { get; set; }
    public double RagTopScore { get; set; }
    public bool ToolCalled { get; set; }
    public bool ConsultationCreated { get; set; }
    public int InputTokens { get; set; }
    public int OutputTokens { get; set; }
    public string Status { get; set; } = "SUCCESS";
    public string? ErrorReason { get; set; }
}

public sealed record PreparedAiTurnContext(
    string CleanMessage,
    IReadOnlyList<GeminiHistoryTurn> RecentHistory,
    bool AlreadyBooked,
    bool AllowTool,
    bool CanUseFaqCache,
    string? CachedReply);

public sealed record ResolvedAiPromptContext(
    AiRagResult RagResult,
    string SystemPrompt,
    IReadOnlyList<string> HighlightTitles);
