using GymX.Application.Common.Interfaces.Ai;

namespace GymX.Infrastructure.Services.Ai;

public sealed class AiKnowledgeRetriever(
    IAiKnowledgeIndexBuilder indexBuilder,
    IGeminiClient geminiClient)
    : IAiKnowledgeRetriever
{
    public async Task<AiRagResult> RetrieveAsync(
        string query,
        int topK = 6,
        CancellationToken cancellationToken = default)
    {
        var index = await indexBuilder.GetOrBuildAsync(cancellationToken);
        if (index.Chunks.Count == 0)
        {
            return new AiRagResult([], index.CatalogReferenceText, 0, false);
        }

        float[]? queryVector = null;
        if (geminiClient.IsConfigured && !string.IsNullOrWhiteSpace(query))
        {
            var queryEmbeddings = await geminiClient.EmbedBatchAsync([query], "RETRIEVAL_QUERY", cancellationToken);
            if (queryEmbeddings.Count > 0 && queryEmbeddings[0].Length > 0)
            {
                queryVector = queryEmbeddings[0];
            }
        }

        var normalizedQueryTokens = AiTextSimilarity.TokenizeNormalized(query);
        var usedEmbedding = queryVector is not null;

        var scored = index.Chunks
            .Select(chunk =>
            {
                var cosine = (queryVector is not null && chunk.Embedding is { Length: > 0 })
                    ? AiTextSimilarity.ComputeCosineSimilarity(queryVector, chunk.Embedding)
                    : 0d;

                var lexical = AiTextSimilarity.ComputeLexicalOverlap(normalizedQueryTokens, $"{chunk.Title} {chunk.Content}");
                var categoryBoost = AiTextSimilarity.ComputeCategoryIntentBoost(normalizedQueryTokens, chunk.Category);
                var combined = usedEmbedding
                    ? (cosine * 0.75d) + (lexical * 0.20d) + (categoryBoost * 0.05d)
                    : Math.Clamp(lexical + categoryBoost, 0d, 1.5d);

                return new { Chunk = chunk, Score = combined };
            })
            .OrderByDescending(item => item.Score)
            .ThenBy(item => item.Chunk.Category == "CLUB_INFO" ? 0 : 1)
            .Take(Math.Max(1, topK))
            .ToList();

        var topChunks = scored.Select(item => item.Chunk).ToList();
        var topScore = scored.Count > 0 ? Math.Round(scored[0].Score, 4) : 0d;

        return new AiRagResult(topChunks, index.CatalogReferenceText, topScore, usedEmbedding);
    }

    public Task InvalidateAsync(CancellationToken cancellationToken = default) =>
        indexBuilder.InvalidateAsync(cancellationToken);
}
