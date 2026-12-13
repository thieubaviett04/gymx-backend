using System.Diagnostics;
using GymX.Application.Common.Interfaces.Ai;
using GymX.Application.Modules.AiConsultation.DTOs.Request;
using GymX.Application.Modules.AiConsultation.DTOs.Response;
using GymX.Application.Modules.ConsultationRequests.DTOs.Response;
using GymX.Domain.Common.Models;
using GymX.Domain.Constants;

namespace GymX.Infrastructure.Services.Ai;

public sealed class AiConsultationOrchestrator(
    AiConsultationContextCoordinator contextCoordinator,
    AiConsultationStreamRunner streamRunner,
    IGeminiClient geminiClient,
    IAiToolExecutor toolExecutor,
    IAiResponseBuilder responseBuilder)
    : IAiConsultationOrchestrator
{
    public IAsyncEnumerable<AiChatStreamChunkDto> StreamAsync(
        string sessionId,
        string message,
        IReadOnlyList<AiChatHistoryItemPayload> history,
        string clientIp,
        CancellationToken cancellationToken = default) =>
        streamRunner.StreamAsync(sessionId, message, history, clientIp, cancellationToken);

    public async Task<Result<AiChatResponseDto>> SendAsync(
        string sessionId,
        string message,
        IReadOnlyList<AiChatHistoryItemPayload> history,
        string clientIp,
        CancellationToken cancellationToken = default)
    {
        var stopwatch = Stopwatch.StartNew();
        var effectiveSessionId = contextCoordinator.NormalizeSessionId(sessionId);
        var traceState = new AiConsultationTraceState();

        try
        {
            var (cleanMessage, blockedResponse) = await contextCoordinator.EvaluateAccessAsync(
                effectiveSessionId,
                message,
                clientIp,
                stopwatch.ElapsedMilliseconds,
                traceState,
                cancellationToken);

            if (blockedResponse is not null)
            {
                return Result.Success(blockedResponse);
            }

            var turnContext = await contextCoordinator.PrepareTurnAsync(
                effectiveSessionId,
                cleanMessage!,
                history,
                traceState,
                cancellationToken);

            if (!string.IsNullOrWhiteSpace(turnContext.CachedReply))
            {
                return Result.Success(responseBuilder.BuildStaticResponse(
                    effectiveSessionId,
                    turnContext.CachedReply,
                    traceState.RouteTier,
                    traceState.ModelUsed,
                    stopwatch.ElapsedMilliseconds,
                    cacheHit: true));
            }

            var promptContext = await contextCoordinator.ResolvePromptContextAsync(turnContext, traceState, cancellationToken);

            if (!geminiClient.IsConfigured)
            {
                traceState.Status = "UNCONFIGURED_FALLBACK";
                traceState.ModelUsed = "rule-fallback";
                return Result.Success(responseBuilder.BuildStaticResponse(
                    effectiveSessionId,
                    responseBuilder.BuildContextFallbackReply(promptContext.RagResult),
                    traceState.RouteTier,
                    traceState.ModelUsed,
                    stopwatch.ElapsedMilliseconds));
            }

            var wrappedUserMessage = contextCoordinator.WrapUserMessage(turnContext.CleanMessage);
            var toolDeclaration = turnContext.AllowTool ? toolExecutor.CreateConsultationToolDeclaration : null;
            var generateResult = await GenerateWithFallbackAsync(
                traceState.RouteTier,
                promptContext.SystemPrompt,
                turnContext.RecentHistory,
                wrappedUserMessage,
                toolDeclaration,
                cancellationToken);

            traceState.RouteTier = generateResult.EffectiveRouteTier;
            traceState.ModelUsed = generateResult.Result.ModelUsed;
            traceState.InputTokens += generateResult.Result.InputTokens;
            traceState.OutputTokens += generateResult.Result.OutputTokens;

            if (!generateResult.Result.IsSuccess)
            {
                traceState.Status = generateResult.Result.IsRateLimited ? "GEMINI_RATE_LIMITED" : "GEMINI_ERROR";
                traceState.ErrorReason = generateResult.Result.ErrorReason;
                return Result.Success(responseBuilder.BuildStaticResponse(
                    effectiveSessionId,
                    responseBuilder.BuildContextFallbackReply(promptContext.RagResult),
                    traceState.RouteTier,
                    traceState.ModelUsed,
                    stopwatch.ElapsedMilliseconds));
            }

            ConsultationRequestDto? createdConsultation = null;
            var finalReply = generateResult.Result.Text ?? string.Empty;

            if (generateResult.Result.ToolCall is { } toolCall && toolExecutor.CanHandle(toolCall.Name))
            {
                traceState.ToolCalled = true;
                var execResult = await toolExecutor.ExecuteAsync(effectiveSessionId, turnContext.AlreadyBooked, toolCall, cancellationToken);
                createdConsultation = execResult.CreatedConsultation;
                traceState.ConsultationCreated = execResult.WasExecuted;

                var continuationResult = await geminiClient.GenerateAsync(
                    new GeminiGenerateRequest(
                        AiRouteTier.Lite,
                        promptContext.SystemPrompt,
                        turnContext.RecentHistory,
                        wrappedUserMessage,
                        null,
                        new GeminiFunctionContinuation(toolCall.Name, toolCall.Arguments, execResult.ToolResponsePayload)),
                    cancellationToken);

                traceState.InputTokens += continuationResult.InputTokens;
                traceState.OutputTokens += continuationResult.OutputTokens;

                finalReply = continuationResult.IsSuccess && !string.IsNullOrWhiteSpace(continuationResult.Text)
                    ? continuationResult.Text
                    : responseBuilder.BuildToolConfirmationFallback(createdConsultation);
            }

            if (string.IsNullOrWhiteSpace(finalReply))
            {
                finalReply = responseBuilder.BuildContextFallbackReply(promptContext.RagResult);
            }

            await contextCoordinator.SaveFaqCacheIfEligibleAsync(turnContext, traceState.ToolCalled, finalReply, cancellationToken);

            return Result.Success(responseBuilder.BuildSuccessResponse(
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

    private async Task<(string EffectiveRouteTier, GeminiGenerateResult Result)> GenerateWithFallbackAsync(
        string initialRouteTier,
        string systemPrompt,
        IReadOnlyList<GeminiHistoryTurn> history,
        string userMessage,
        GeminiFunctionDeclaration? toolDeclaration,
        CancellationToken cancellationToken)
    {
        var firstResult = await geminiClient.GenerateAsync(
            new GeminiGenerateRequest(initialRouteTier, systemPrompt, history, userMessage, toolDeclaration),
            cancellationToken);

        if (firstResult.IsSuccess || !string.Equals(initialRouteTier, AiRouteTier.Standard, StringComparison.OrdinalIgnoreCase))
        {
            return (initialRouteTier, firstResult);
        }

        var fallbackResult = await geminiClient.GenerateAsync(
            new GeminiGenerateRequest(AiRouteTier.Lite, systemPrompt, history, userMessage, toolDeclaration),
            cancellationToken);

        return (AiRouteTier.LiteFallback, fallbackResult);
    }
}
