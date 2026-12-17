namespace GymX.Application.Modules.AiConsultation.DTOs.Request;

public sealed class AiChatRequestPayload
{
    public string? SessionId { get; set; }
    public string Message { get; set; } = string.Empty;
    public List<AiChatHistoryItemPayload>? History { get; set; }
}
