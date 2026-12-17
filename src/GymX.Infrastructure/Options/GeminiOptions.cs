namespace GymX.Infrastructure.Options;

public class GeminiOptions
{
    public const string SectionName = "Gemini";

    public string ApiKey { get; set; } = string.Empty;
    public string BaseUrl { get; set; } = "https://generativelanguage.googleapis.com/v1beta";
    public string LiteModel { get; set; } = "gemini-3.5-flash-lite";
    public string ProModel { get; set; } = "gemini-3-flash-preview";
    public string EmbeddingModel { get; set; } = "gemini-embedding-001";
    public int TimeoutSeconds { get; set; } = 12;
    public int RateLimitPerMinute { get; set; } = 12;
    public int RateLimitPerDay { get; set; } = 80;
}
