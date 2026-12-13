using GymX.Application.Modules.AiConsultation.DTOs.Request;
using GymX.Application.Modules.AiConsultation.DTOs.Response;
using MediatR;

namespace GymX.Application.Modules.AiConsultation.Commands.StreamAiChat;

public sealed record StreamAiChatCommand(
    string SessionId,
    string Message,
    IReadOnlyList<AiChatHistoryItemPayload> History,
    string ClientIp) : IStreamRequest<AiChatStreamChunkDto>;
