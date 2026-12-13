using GymX.Application.Common.Interfaces.Ai;
using GymX.Application.Modules.AiConsultation.DTOs.Response;
using GymX.Domain.Common.Models;
using MediatR;

namespace GymX.Application.Modules.AiConsultation.Commands.SendAiChat;

public sealed class SendAiChatCommandHandler(IAiConsultationOrchestrator orchestrator)
    : IRequestHandler<SendAiChatCommand, Result<AiChatResponseDto>>
{
    public Task<Result<AiChatResponseDto>> Handle(
        SendAiChatCommand request,
        CancellationToken cancellationToken) =>
        orchestrator.SendAsync(
            request.SessionId,
            request.Message,
            request.History,
            request.ClientIp,
            cancellationToken);
}
