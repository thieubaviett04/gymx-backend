using GymX.Application.Modules.ConsultationRequests.DTOs.Response;

namespace GymX.Application.Modules.AiConsultation.DTOs.Response;

public sealed class AiChatResponseDto
{
    public string SessionId { get; set; } = string.Empty;
    public string Reply { get; set; } = string.Empty;
    public List<string> QuickReplies { get; set; } = [];
    public ConsultationRequestDto? CreatedConsultation { get; set; }
    public AiChatMetaDto Meta { get; set; } = new();
}
