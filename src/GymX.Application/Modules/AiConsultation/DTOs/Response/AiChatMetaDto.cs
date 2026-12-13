namespace GymX.Application.Modules.AiConsultation.DTOs.Response;

public sealed class AiChatMetaDto
{
    public string RouteTier { get; set; } = string.Empty;
    public string ModelUsed { get; set; } = string.Empty;
    public bool CacheHit { get; set; }
    public bool GuardBlocked { get; set; }
    public long LatencyMs { get; set; }
}
