using GymX.Application.Modules.AiConsultation.DTOs.Request;
using GymX.Application.Modules.AiConsultation.DTOs.Response;
using GymX.Domain.Common.Models;
using MediatR;

namespace GymX.Application.Modules.AiConsultation.Commands.SendAiChat;

public sealed record SendAiChatCommand(
    string SessionId,
    string Message,
    IReadOnlyList<AiChatHistoryItemPayload> History,
    string ClientIp)
    : IRequest<Result<AiChatResponseDto>>;
