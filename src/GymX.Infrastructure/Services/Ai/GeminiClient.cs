using System.Net;
using System.Net.Http.Json;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.Json.Serialization;
using GymX.Application.Common.Interfaces.Ai;
using GymX.Infrastructure.Options;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace GymX.Infrastructure.Services.Ai;

public sealed class GeminiClient(
    HttpClient httpClient,
    IOptions<GeminiOptions> optionsAccessor,
    ILogger<GeminiClient> logger)
    : IGeminiClient
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    private readonly GeminiOptions options = optionsAccessor.Value;

    public bool IsConfigured => !string.IsNullOrWhiteSpace(ResolveApiKey());

    public string ResolveModelName(string modelTier) =>
        string.Equals(modelTier, "LITE", StringComparison.OrdinalIgnoreCase)
            ? options.LiteModel
            : options.ProModel;

    public async Task<GeminiGenerateResult> GenerateAsync(
        GeminiGenerateRequest request,
        CancellationToken cancellationToken = default)
    {
        var apiKey = ResolveApiKey();
        var modelName = ResolveModelName(request.ModelTier);

        if (string.IsNullOrWhiteSpace(apiKey))
        {
            return new GeminiGenerateResult(false, null, null, modelName, 0, 0, false, "Gemini API key is not configured.");
        }

        var body = GeminiPayloadMapper.BuildGenerateRequestBody(request);
        var endpoint = $"{options.BaseUrl.TrimEnd('/')}/models/{modelName}:generateContent";

        try
        {
            using var httpRequest = new HttpRequestMessage(HttpMethod.Post, endpoint);
            httpRequest.Headers.Add("x-goog-api-key", apiKey);
            httpRequest.Content = JsonContent.Create(body, options: JsonOptions);

            using var response = await httpClient.SendAsync(httpRequest, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                var errorBody = await response.Content.ReadAsStringAsync(cancellationToken);
                var isRateLimited = response.StatusCode == HttpStatusCode.TooManyRequests;
                logger.LogWarning("Gemini generateContent failed ({StatusCode}) on {Model}: {Body}", (int)response.StatusCode, modelName, errorBody);
                return new GeminiGenerateResult(false, null, null, modelName, 0, 0, isRateLimited, $"HTTP {(int)response.StatusCode}");
            }

            await using var responseStream = await response.Content.ReadAsStreamAsync(cancellationToken);
            using var document = await JsonDocument.ParseAsync(responseStream, cancellationToken: cancellationToken);
            return GeminiPayloadMapper.ParseGenerateResponse(document.RootElement, modelName);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            logger.LogWarning(exception, "Gemini generateContent threw exception on model {Model}.", modelName);
            return new GeminiGenerateResult(false, null, null, modelName, 0, 0, false, exception.GetType().Name);
        }
    }

    public async IAsyncEnumerable<GeminiStreamChunk> StreamGenerateAsync(
        GeminiGenerateRequest request,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        var apiKey = ResolveApiKey();
        var modelName = ResolveModelName(request.ModelTier);

        if (string.IsNullOrWhiteSpace(apiKey))
        {
            yield return new GeminiStreamChunk(false, null, null, modelName, 0, 0, true, false, "Gemini API key is not configured.");
            yield break;
        }

        var body = GeminiPayloadMapper.BuildGenerateRequestBody(request);
        var endpoint = $"{options.BaseUrl.TrimEnd('/')}/models/{modelName}:streamGenerateContent?alt=sse";

        HttpResponseMessage? response = null;
        GeminiStreamChunk? immediateFailure = null;

        try
        {
            using var httpRequest = new HttpRequestMessage(HttpMethod.Post, endpoint);
            httpRequest.Headers.Add("x-goog-api-key", apiKey);
            httpRequest.Content = JsonContent.Create(body, options: JsonOptions);

            response = await httpClient.SendAsync(httpRequest, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                var errorBody = await response.Content.ReadAsStringAsync(cancellationToken);
                var isRateLimited = response.StatusCode == HttpStatusCode.TooManyRequests;
                logger.LogWarning("Gemini streamGenerateContent failed ({StatusCode}) on {Model}: {Body}", (int)response.StatusCode, modelName, errorBody);
                immediateFailure = new GeminiStreamChunk(false, null, null, modelName, 0, 0, true, isRateLimited, $"HTTP {(int)response.StatusCode}");
                response.Dispose();
                response = null;
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            response?.Dispose();
            throw;
        }
        catch (Exception exception)
        {
            response?.Dispose();
            response = null;
            logger.LogWarning(exception, "Gemini streamGenerateContent threw exception on model {Model}.", modelName);
            immediateFailure = new GeminiStreamChunk(false, null, null, modelName, 0, 0, true, false, exception.GetType().Name);
        }

        if (immediateFailure is not null)
        {
            yield return immediateFailure;
            yield break;
        }

        if (response is null)
        {
            yield break;
        }

        using (response)
        {
            await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
            using var reader = new StreamReader(stream);

            while (true)
            {
                string? line;
                GeminiStreamChunk? readFailure = null;

                try
                {
                    line = await reader.ReadLineAsync(cancellationToken);
                }
                catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                {
                    throw;
                }
                catch (Exception exception)
                {
                    logger.LogWarning(exception, "Gemini stream read interrupted on model {Model}.", modelName);
                    readFailure = new GeminiStreamChunk(false, null, null, modelName, 0, 0, true, false, exception.GetType().Name);
                    line = null;
                }

                if (readFailure is not null)
                {
                    yield return readFailure;
                    yield break;
                }

                if (line is null)
                {
                    break;
                }

                if (!line.StartsWith("data:", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                var jsonPayload = line[5..].Trim();
                if (string.IsNullOrWhiteSpace(jsonPayload) || jsonPayload == "[DONE]")
                {
                    continue;
                }

                GeminiStreamChunk? parsedChunk = null;
                try
                {
                    using var document = JsonDocument.Parse(jsonPayload);
                    parsedChunk = GeminiPayloadMapper.ParseStreamChunk(document.RootElement, modelName);
                }
                catch (JsonException)
                {
                    parsedChunk = null;
                }

                if (parsedChunk is not null)
                {
                    yield return parsedChunk;
                }
            }
        }

        yield return new GeminiStreamChunk(true, null, null, modelName, 0, 0, true);
    }

    public async Task<IReadOnlyList<float[]>> EmbedBatchAsync(
        IReadOnlyList<string> texts,
        string taskType = "RETRIEVAL_DOCUMENT",
        CancellationToken cancellationToken = default)
    {
        var apiKey = ResolveApiKey();
        if (string.IsNullOrWhiteSpace(apiKey) || texts.Count == 0)
        {
            return [];
        }

        var body = GeminiPayloadMapper.BuildBatchEmbedRequestBody(texts, options.EmbeddingModel, taskType);
        var endpoint = $"{options.BaseUrl.TrimEnd('/')}/models/{options.EmbeddingModel}:batchEmbedContents";

        try
        {
            using var httpRequest = new HttpRequestMessage(HttpMethod.Post, endpoint);
            httpRequest.Headers.Add("x-goog-api-key", apiKey);
            httpRequest.Content = JsonContent.Create(body, options: JsonOptions);

            using var response = await httpClient.SendAsync(httpRequest, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                var errorBody = await response.Content.ReadAsStringAsync(cancellationToken);
                logger.LogWarning("Gemini batchEmbedContents failed ({StatusCode}): {Body}", (int)response.StatusCode, errorBody);
                return [];
            }

            await using var responseStream = await response.Content.ReadAsStreamAsync(cancellationToken);
            using var document = await JsonDocument.ParseAsync(responseStream, cancellationToken: cancellationToken);
            return GeminiPayloadMapper.ParseBatchEmbedResponse(document.RootElement);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            logger.LogWarning(exception, "Gemini batchEmbedContents threw exception.");
            return [];
        }
    }

    private string ResolveApiKey()
    {
        if (!string.IsNullOrWhiteSpace(options.ApiKey))
        {
            return options.ApiKey.Trim();
        }

        return Environment.GetEnvironmentVariable("GEMINI_API_KEY")?.Trim() ?? string.Empty;
    }
}
