namespace GymX.Application.Modules.AiConsultation.DTOs.Request;

public sealed class AiChatHistoryItemPayload
{
    public string Role { get; set; } = string.Empty;
    public string Text { get; set; } = string.Empty;
}
