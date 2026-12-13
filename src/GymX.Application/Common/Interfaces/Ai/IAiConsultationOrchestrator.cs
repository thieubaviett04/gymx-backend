using GymX.Application.Modules.AiConsultation.DTOs.Request;
using GymX.Application.Modules.AiConsultation.DTOs.Response;
using GymX.Domain.Common.Models;

namespace GymX.Application.Common.Interfaces.Ai;

public interface IAiConsultationOrchestrator
{
    Task<Result<AiChatResponseDto>> SendAsync(
        string sessionId,
        string message,
        IReadOnlyList<AiChatHistoryItemPayload> history,
        string clientIp,
        CancellationToken cancellationToken = default);

    IAsyncEnumerable<AiChatStreamChunkDto> StreamAsync(
        string sessionId,
        string message,
        IReadOnlyList<AiChatHistoryItemPayload> history,
        string clientIp,
        CancellationToken cancellationToken = default);
}
