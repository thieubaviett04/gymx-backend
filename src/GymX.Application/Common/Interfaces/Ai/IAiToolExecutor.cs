using GymX.Application.Modules.ConsultationRequests.DTOs.Response;

namespace GymX.Application.Common.Interfaces.Ai;

public sealed record AiToolExecutionResult(
    bool WasExecuted,
    object ToolResponsePayload,
    ConsultationRequestDto? CreatedConsultation);

public interface IAiToolExecutor
{
    GeminiFunctionDeclaration CreateConsultationToolDeclaration { get; }
    bool CanHandle(string toolName);
    Task<AiToolExecutionResult> ExecuteAsync(
        string sessionId,
        bool alreadyBookedInSession,
        GeminiToolCall toolCall,
        CancellationToken cancellationToken = default);
}
