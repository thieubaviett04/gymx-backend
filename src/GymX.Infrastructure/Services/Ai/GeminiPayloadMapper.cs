using System.Text.Json;
using GymX.Application.Common.Interfaces.Ai;

namespace GymX.Infrastructure.Services.Ai;

internal static class GeminiPayloadMapper
{
    public static object BuildGenerateRequestBody(GeminiGenerateRequest request)
    {
        var contents = new List<object>();

        foreach (var turn in request.History)
        {
            var normalizedRole = string.Equals(turn.Role, "model", StringComparison.OrdinalIgnoreCase)
                ? "model"
                : "user";

            contents.Add(new
            {
                role = normalizedRole,
                parts = new object[] { new { text = turn.Text } }
            });
        }

        contents.Add(new
        {
            role = "user",
            parts = new object[] { new { text = request.UserMessage } }
        });

        if (request.FunctionContinuation is not null)
        {
            contents.Add(new
            {
                role = "model",
                parts = new object[]
                {
                    new
                    {
                        functionCall = new
                        {
                            name = request.FunctionContinuation.ToolName,
                            args = request.FunctionContinuation.ToolArguments
                        }
                    }
                }
            });

            contents.Add(new
            {
                role = "user",
                parts = new object[]
                {
                    new
                    {
                        functionResponse = new
                        {
                            name = request.FunctionContinuation.ToolName,
                            response = request.FunctionContinuation.ToolResponsePayload
                        }
                    }
                }
            });
        }

        object? tools = request.ToolDeclaration is not null
            ? new object[]
            {
                new
                {
                    functionDeclarations = new object[]
                    {
                        new
                        {
                            name = request.ToolDeclaration.Name,
                            description = request.ToolDeclaration.Description,
                            parameters = request.ToolDeclaration.ParametersSchema
                        }
                    }
                }
            }
            : null;

        return new
        {
            systemInstruction = new
            {
                parts = new object[] { new { text = request.SystemPrompt } }
            },
            contents,
            tools,
            generationConfig = new
            {
                temperature = request.Temperature,
                maxOutputTokens = request.MaxOutputTokens,
                thinkingConfig = new
                {
                    thinkingLevel = "MINIMAL"
                }
            }
        };
    }

    public static object BuildBatchEmbedRequestBody(
        IReadOnlyList<string> texts,
        string embeddingModel,
        string taskType)
    {
        var modelPath = $"models/{embeddingModel}";
        var requests = texts.Select(text => new
        {
            model = modelPath,
            content = new
            {
                parts = new object[] { new { text } }
            },
            taskType
        }).ToArray();

        return new { requests };
    }

    public static GeminiGenerateResult ParseGenerateResponse(JsonElement root, string modelName)
    {
        var inputTokens = 0;
        var outputTokens = 0;

        if (root.TryGetProperty("usageMetadata", out var usageElement))
        {
            if (usageElement.TryGetProperty("promptTokenCount", out var promptCount))
            {
                inputTokens = promptCount.GetInt32();
            }

            if (usageElement.TryGetProperty("candidatesTokenCount", out var candidateCount))
            {
                outputTokens = candidateCount.GetInt32();
            }
        }

        if (!root.TryGetProperty("candidates", out var candidates) || candidates.GetArrayLength() == 0)
        {
            return new GeminiGenerateResult(false, null, null, modelName, inputTokens, outputTokens, false, "Empty Gemini candidates.");
        }

        var firstCandidate = candidates[0];
        if (!firstCandidate.TryGetProperty("content", out var contentElement) ||
            !contentElement.TryGetProperty("parts", out var partsElement))
        {
            return new GeminiGenerateResult(false, null, null, modelName, inputTokens, outputTokens, false, "Missing parts in Gemini response.");
        }

        string? textReply = null;
        GeminiToolCall? toolCall = null;

        foreach (var part in partsElement.EnumerateArray())
        {
            if (part.TryGetProperty("thought", out var thoughtElement) &&
                thoughtElement.ValueKind == JsonValueKind.True)
            {
                continue;
            }

            if (part.TryGetProperty("functionCall", out var functionCallElement))
            {
                var toolName = functionCallElement.GetProperty("name").GetString() ?? string.Empty;
                var arguments = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);

                if (functionCallElement.TryGetProperty("args", out var argsElement) &&
                    argsElement.ValueKind == JsonValueKind.Object)
                {
                    foreach (var prop in argsElement.EnumerateObject())
                    {
                        arguments[prop.Name] = ExtractJsonValue(prop.Value);
                    }
                }

                toolCall = new GeminiToolCall(toolName, arguments);
            }
            else if (part.TryGetProperty("text", out var textElement))
            {
                var chunk = textElement.GetString();
                if (!string.IsNullOrEmpty(chunk))
                {
                    textReply = textReply is null ? chunk : $"{textReply}{chunk}";
                }
            }
        }

        return new GeminiGenerateResult(true, textReply?.Trim(), toolCall, modelName, inputTokens, outputTokens);
    }

    public static GeminiStreamChunk? ParseStreamChunk(JsonElement root, string modelName)
    {
        var inputTokens = 0;
        var outputTokens = 0;

        if (root.TryGetProperty("usageMetadata", out var usageElement))
        {
            if (usageElement.TryGetProperty("promptTokenCount", out var promptCount))
            {
                inputTokens = promptCount.GetInt32();
            }

            if (usageElement.TryGetProperty("candidatesTokenCount", out var candidateCount))
            {
                outputTokens = candidateCount.GetInt32();
            }
        }

        if (!root.TryGetProperty("candidates", out var candidates) || candidates.GetArrayLength() == 0)
        {
            return null;
        }

        var firstCandidate = candidates[0];
        if (!firstCandidate.TryGetProperty("content", out var contentElement) ||
            !contentElement.TryGetProperty("parts", out var partsElement))
        {
            return inputTokens > 0 || outputTokens > 0
                ? new GeminiStreamChunk(true, null, null, modelName, inputTokens, outputTokens, true)
                : null;
        }

        string? textDelta = null;
        GeminiToolCall? toolCall = null;

        foreach (var part in partsElement.EnumerateArray())
        {
            if (part.TryGetProperty("thought", out var thoughtElement) &&
                thoughtElement.ValueKind == JsonValueKind.True)
            {
                continue;
            }

            if (part.TryGetProperty("functionCall", out var functionCallElement))
            {
                var toolName = functionCallElement.GetProperty("name").GetString() ?? string.Empty;
                var arguments = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);

                if (functionCallElement.TryGetProperty("args", out var argsElement) &&
                    argsElement.ValueKind == JsonValueKind.Object)
                {
                    foreach (var prop in argsElement.EnumerateObject())
                    {
                        arguments[prop.Name] = ExtractJsonValue(prop.Value);
                    }
                }

                toolCall = new GeminiToolCall(toolName, arguments);
            }
            else if (part.TryGetProperty("text", out var textElement))
            {
                var delta = textElement.GetString();
                if (!string.IsNullOrEmpty(delta))
                {
                    textDelta = textDelta is null ? delta : $"{textDelta}{delta}";
                }
            }
        }

        if (textDelta is null && toolCall is null && inputTokens == 0 && outputTokens == 0)
        {
            return null;
        }

        return new GeminiStreamChunk(true, textDelta, toolCall, modelName, inputTokens, outputTokens);
    }

    public static IReadOnlyList<float[]> ParseBatchEmbedResponse(JsonElement root)
    {
        if (!root.TryGetProperty("embeddings", out var embeddingsElement))
        {
            return [];
        }

        var vectors = new List<float[]>(embeddingsElement.GetArrayLength());
        foreach (var item in embeddingsElement.EnumerateArray())
        {
            if (!item.TryGetProperty("values", out var valuesElement))
            {
                vectors.Add([]);
                continue;
            }

            var vector = new float[valuesElement.GetArrayLength()];
            var index = 0;
            foreach (var val in valuesElement.EnumerateArray())
            {
                vector[index++] = val.GetSingle();
            }

            vectors.Add(vector);
        }

        return vectors;
    }

    private static object? ExtractJsonValue(JsonElement element) => element.ValueKind switch
    {
        JsonValueKind.String => element.GetString(),
        JsonValueKind.Number when element.TryGetInt64(out var intVal) => intVal,
        JsonValueKind.Number => element.GetDouble(),
        JsonValueKind.True => true,
        JsonValueKind.False => false,
        JsonValueKind.Null or JsonValueKind.Undefined => null,
        _ => element.GetRawText()
    };
}
