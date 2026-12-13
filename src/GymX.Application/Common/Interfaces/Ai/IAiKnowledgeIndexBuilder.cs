namespace GymX.Application.Common.Interfaces.Ai;

public sealed record CachedKnowledgeIndex(
    List<AiKnowledgeChunk> Chunks,
    string CatalogReferenceText);

public interface IAiKnowledgeIndexBuilder
{
    Task<CachedKnowledgeIndex> GetOrBuildAsync(CancellationToken cancellationToken = default);
    Task InvalidateAsync(CancellationToken cancellationToken = default);
}
