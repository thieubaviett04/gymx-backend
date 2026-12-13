namespace GymX.Application.Common.Interfaces.Ai;

public sealed record AiKnowledgeChunk(
    string Id,
    string Category,
    string Title,
    string Content,
    float[]? Embedding = null);

public sealed record AiRagResult(
    IReadOnlyList<AiKnowledgeChunk> TopChunks,
    string CatalogReferenceText,
    double TopScore,
    bool UsedEmbedding);

public interface IAiKnowledgeRetriever
{
    Task<AiRagResult> RetrieveAsync(string query, int topK = 6, CancellationToken cancellationToken = default);
    Task InvalidateAsync(CancellationToken cancellationToken = default);
}
