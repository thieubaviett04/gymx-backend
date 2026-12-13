namespace GymX.Application.Modules.AiConsultation.DTOs.Response;

public sealed class AiChatStreamChunkDto
{
    public string Type { get; init; } = string.Empty;
    public string? Message { get; init; }
    public string? Delta { get; init; }
    public List<string>? Highlights { get; init; }
    public AiChatResponseDto? Response { get; init; }
}
