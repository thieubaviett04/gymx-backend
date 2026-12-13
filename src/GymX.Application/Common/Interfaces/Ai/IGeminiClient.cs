namespace GymX.Application.Common.Interfaces.Ai;

public sealed record GeminiHistoryTurn(string Role, string Text);

public sealed record GeminiFunctionDeclaration(
    string Name,
    string Description,
    object ParametersSchema);

public sealed record GeminiToolCall(
    string Name,
    IReadOnlyDictionary<string, object?> Arguments);

public sealed record GeminiFunctionContinuation(
    string ToolName,
    IReadOnlyDictionary<string, object?> ToolArguments,
    object ToolResponsePayload);

public sealed record GeminiGenerateRequest(
    string ModelTier,
    string SystemPrompt,
    IReadOnlyList<GeminiHistoryTurn> History,
    string UserMessage,
    GeminiFunctionDeclaration? ToolDeclaration = null,
    GeminiFunctionContinuation? FunctionContinuation = null,
    int MaxOutputTokens = 2048,
    double Temperature = 0.35);

public sealed record GeminiGenerateResult(
    bool IsSuccess,
    string? Text,
    GeminiToolCall? ToolCall,
    string ModelUsed,
    int InputTokens,
    int OutputTokens,
    bool IsRateLimited = false,
    string? ErrorReason = null);

public sealed record GeminiStreamChunk(
    bool IsSuccess,
    string? TextDelta,
    GeminiToolCall? ToolCall,
    string ModelUsed,
    int InputTokens,
    int OutputTokens,
    bool IsCompleted = false,
    bool IsRateLimited = false,
    string? ErrorReason = null);

public interface IGeminiClient
{
    bool IsConfigured { get; }
    string ResolveModelName(string modelTier);
    Task<GeminiGenerateResult> GenerateAsync(GeminiGenerateRequest request, CancellationToken cancellationToken = default);
    IAsyncEnumerable<GeminiStreamChunk> StreamGenerateAsync(GeminiGenerateRequest request, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<float[]>> EmbedBatchAsync(
        IReadOnlyList<string> texts,
        string taskType = "RETRIEVAL_DOCUMENT",
        CancellationToken cancellationToken = default);
}
