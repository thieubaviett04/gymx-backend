using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Text;
using GymX.Application.Common.Interfaces.Ai;
using GymX.Application.Modules.AiConsultation.DTOs.Request;
using GymX.Application.Modules.AiConsultation.DTOs.Response;
using GymX.Application.Modules.ConsultationRequests.DTOs.Response;
using GymX.Domain.Constants;

namespace GymX.Infrastructure.Services.Ai;

public sealed class AiConsultationStreamRunner(
    AiConsultationContextCoordinator contextCoordinator,
    IGeminiClient geminiClient,
    IAiToolExecutor toolExecutor,
    IAiResponseBuilder responseBuilder)
{
    public async IAsyncEnumerable<AiChatStreamChunkDto> StreamAsync(
        string sessionId,
        string message,
        IReadOnlyList<AiChatHistoryItemPayload> history,
        string clientIp,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        var stopwatch = Stopwatch.StartNew();
        var effectiveSessionId = contextCoordinator.NormalizeSessionId(sessionId);
        var traceState = new AiConsultationTraceState();

        try
        {
            yield return responseBuilder.BuildStreamStatus("Đang phân tích câu hỏi...");

            var (cleanMessage, blockedResponse) = await contextCoordinator.EvaluateAccessAsync(
                effectiveSessionId,
                message,
                clientIp,
                stopwatch.ElapsedMilliseconds,
                traceState,
                cancellationToken);

            if (blockedResponse is not null)
            {
                yield return responseBuilder.BuildStreamDelta(blockedResponse.Reply);
                yield return responseBuilder.BuildStreamDone(blockedResponse);
                yield break;
            }

            var turnContext = await contextCoordinator.PrepareTurnAsync(
                effectiveSessionId,
                cleanMessage!,
                history,
                traceState,
                cancellationToken);

            if (!string.IsNullOrWhiteSpace(turnContext.CachedReply))
            {
                yield return responseBuilder.BuildStreamDelta(turnContext.CachedReply);
                yield return responseBuilder.BuildStreamDone(responseBuilder.BuildStaticResponse(
                    effectiveSessionId,
                    turnContext.CachedReply,
                    traceState.RouteTier,
                    traceState.ModelUsed,
                    stopwatch.ElapsedMilliseconds,
                    cacheHit: true));
                yield break;
            }

            yield return responseBuilder.BuildStreamStatus("Đang tìm thông tin phù hợp từ GymX...");

            var promptContext = await contextCoordinator.ResolvePromptContextAsync(turnContext, traceState, cancellationToken);
            if (promptContext.HighlightTitles.Count > 0)
            {
                yield return responseBuilder.BuildStreamContext(promptContext.HighlightTitles);
            }

            if (!geminiClient.IsConfigured)
            {
                traceState.Status = "UNCONFIGURED_FALLBACK";
                traceState.ModelUsed = "rule-fallback";
                var fallbackReply = responseBuilder.BuildContextFallbackReply(promptContext.RagResult);
                yield return responseBuilder.BuildStreamDelta(fallbackReply);
                yield return responseBuilder.BuildStreamDone(responseBuilder.BuildStaticResponse(
                    effectiveSessionId,
                    fallbackReply,
                    traceState.RouteTier,
                    traceState.ModelUsed,
                    stopwatch.ElapsedMilliseconds));
                yield break;
            }

            yield return responseBuilder.BuildStreamStatus("Đang tổng hợp câu trả lời...");

            var wrappedUserMessage = contextCoordinator.WrapUserMessage(turnContext.CleanMessage);
            var toolDeclaration = turnContext.AllowTool ? toolExecutor.CreateConsultationToolDeclaration : null;
            var replyBuilder = new StringBuilder();
            GeminiToolCall? toolCall = null;
            var lastError = (Failed: false, IsRateLimited: false, ErrorReason: (string?)null);

            foreach (var (requestTier, effectiveTier) in ResolveCandidateTiers(traceState.RouteTier))
            {
                traceState.RouteTier = effectiveTier;
                lastError = (false, false, null);

                var generateRequest = new GeminiGenerateRequest(
                    requestTier,
                    promptContext.SystemPrompt,
                    turnContext.RecentHistory,
                    wrappedUserMessage,
                    toolDeclaration);

                await foreach (var chunk in geminiClient.StreamGenerateAsync(generateRequest, cancellationToken))
                {
                    traceState.ModelUsed = chunk.ModelUsed;
                    traceState.InputTokens += chunk.InputTokens;
                    traceState.OutputTokens += chunk.OutputTokens;

                    if (!chunk.IsSuccess)
                    {
                        lastError = (true, chunk.IsRateLimited, chunk.ErrorReason);
                        break;
                    }

                    if (chunk.ToolCall is not null)
                    {
                        toolCall = chunk.ToolCall;
                    }

                    if (!string.IsNullOrEmpty(chunk.TextDelta))
                    {
                        replyBuilder.Append(chunk.TextDelta);
                        yield return responseBuilder.BuildStreamDelta(chunk.TextDelta);
                    }
                }

                if (!lastError.Failed || replyBuilder.Length > 0 || toolCall is not null)
                {
                    break;
                }
            }

            if (lastError.Failed && replyBuilder.Length == 0 && toolCall is null)
            {
                traceState.Status = lastError.IsRateLimited ? "GEMINI_RATE_LIMITED" : "GEMINI_ERROR";
                traceState.ErrorReason = lastError.ErrorReason;
                var contextFallback = responseBuilder.BuildContextFallbackReply(promptContext.RagResult);
                yield return responseBuilder.BuildStreamDelta(contextFallback);
                yield return responseBuilder.BuildStreamDone(responseBuilder.BuildStaticResponse(
                    effectiveSessionId,
                    contextFallback,
                    traceState.RouteTier,
                    traceState.ModelUsed,
                    stopwatch.ElapsedMilliseconds));
                yield break;
            }

            ConsultationRequestDto? createdConsultation = null;
            if (toolCall is not null && toolExecutor.CanHandle(toolCall.Name))
            {
                traceState.ToolCalled = true;
                yield return responseBuilder.BuildStreamStatus("Đang ghi nhận lịch hẹn tới quầy lễ tân...");
                var execResult = await toolExecutor.ExecuteAsync(effectiveSessionId, turnContext.AlreadyBooked, toolCall, cancellationToken);
                createdConsultation = execResult.CreatedConsultation;
                traceState.ConsultationCreated = execResult.WasExecuted;

                var continuationBuilder = new StringBuilder();
                var continuationSuccess = true;
                var continuationRequest = new GeminiGenerateRequest(
                    AiRouteTier.Lite,
                    promptContext.SystemPrompt,
                    turnContext.RecentHistory,
                    wrappedUserMessage,
                    null,
                    new GeminiFunctionContinuation(toolCall.Name, toolCall.Arguments, execResult.ToolResponsePayload));

                await foreach (var chunk in geminiClient.StreamGenerateAsync(continuationRequest, cancellationToken))
                {
                    traceState.InputTokens += chunk.InputTokens;
                    traceState.OutputTokens += chunk.OutputTokens;

                    if (!chunk.IsSuccess)
                    {
                        continuationSuccess = false;
                        break;
                    }

                    if (!string.IsNullOrEmpty(chunk.TextDelta))
                    {
                        continuationBuilder.Append(chunk.TextDelta);
                        replyBuilder.Append(chunk.TextDelta);
                        yield return responseBuilder.BuildStreamDelta(chunk.TextDelta);
                    }
                }

                if (!continuationSuccess && continuationBuilder.Length == 0)
                {
                    var confirmationFallback = responseBuilder.BuildToolConfirmationFallback(createdConsultation);
                    replyBuilder.Append(confirmationFallback);
                    yield return responseBuilder.BuildStreamDelta(confirmationFallback);
                }
            }

            var finalReply = replyBuilder.ToString().Trim();
            if (string.IsNullOrWhiteSpace(finalReply))
            {
                finalReply = responseBuilder.BuildContextFallbackReply(promptContext.RagResult);
                yield return responseBuilder.BuildStreamDelta(finalReply);
            }

            await contextCoordinator.SaveFaqCacheIfEligibleAsync(turnContext, traceState.ToolCalled, finalReply, cancellationToken);

            yield return responseBuilder.BuildStreamDone(responseBuilder.BuildSuccessResponse(
                effectiveSessionId,
                finalReply,
                traceState.RouteTier,
                traceState.ModelUsed,
                stopwatch.ElapsedMilliseconds,
                createdConsultation,
                traceState.ConsultationCreated));
        }
        finally
        {
            stopwatch.Stop();
            await contextCoordinator.RecordTraceAsync(effectiveSessionId, clientIp, message, stopwatch.ElapsedMilliseconds, traceState);
        }
    }

    private static IReadOnlyList<(string RequestTier, string EffectiveTier)> ResolveCandidateTiers(string initialRouteTier) =>
        string.Equals(initialRouteTier, AiRouteTier.Standard, StringComparison.OrdinalIgnoreCase)
            ? [(AiRouteTier.Standard, AiRouteTier.Standard), (AiRouteTier.Lite, AiRouteTier.LiteFallback)]
            : [(initialRouteTier, initialRouteTier)];
}
