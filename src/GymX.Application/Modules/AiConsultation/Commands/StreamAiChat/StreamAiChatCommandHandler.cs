using GymX.Application.Common.Interfaces.Ai;
using GymX.Application.Modules.AiConsultation.DTOs.Response;
using MediatR;

namespace GymX.Application.Modules.AiConsultation.Commands.StreamAiChat;

public sealed class StreamAiChatCommandHandler(IAiConsultationOrchestrator orchestrator)
    : IStreamRequestHandler<StreamAiChatCommand, AiChatStreamChunkDto>
{
    public IAsyncEnumerable<AiChatStreamChunkDto> Handle(
        StreamAiChatCommand request,
        CancellationToken cancellationToken) =>
        orchestrator.StreamAsync(
            request.SessionId,
            request.Message,
            request.History,
            request.ClientIp,
            cancellationToken);
}
