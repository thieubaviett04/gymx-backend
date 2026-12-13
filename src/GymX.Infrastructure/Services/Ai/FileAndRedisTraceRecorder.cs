using System.Text.Json;
using System.Text.RegularExpressions;
using GymX.Application.Common.Interfaces.Ai;
using GymX.Domain.Constants;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace GymX.Infrastructure.Services.Ai;

public sealed partial class FileAndRedisTraceRecorder(
    IAiCacheStore cacheStore,
    ILogger<FileAndRedisTraceRecorder> logger,
    IHostEnvironment hostEnvironment)
    : IAiTraceRecorder
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private readonly SemaphoreSlim fileWriteLock = new(1, 1);

    [GeneratedRegex(@"(\+84|0)([35789])(\d[\d\s\.-]{4,8})(\d{3})")]
    private static partial Regex PhoneMaskRegex();

    [GeneratedRegex(@"([a-zA-Z0-9._%+-]{2})[a-zA-Z0-9._%+-]*@([a-zA-Z0-9.-]+\.[a-zA-Z]{2,})")]
    private static partial Regex EmailMaskRegex();

    public string MaskSensitiveText(string input)
    {
        if (string.IsNullOrWhiteSpace(input))
        {
            return string.Empty;
        }

        var maskedPhone = PhoneMaskRegex().Replace(input, "$1$2**$4");
        var maskedEmail = EmailMaskRegex().Replace(maskedPhone, "$1***@$2");
        return maskedEmail.Length > 140 ? maskedEmail[..140] : maskedEmail;
    }

    public async Task RecordAsync(AiChatTraceEntry entry, CancellationToken cancellationToken = default)
    {
        var safeEntry = entry with
        {
            MaskedIp = MaskSensitiveText(entry.MaskedIp),
            UserPreview = MaskSensitiveText(entry.UserPreview)
        };

        logger.LogInformation(
            "AI_CHAT_TRACE session={SessionId} route={RouteTier} model={Model} cacheHit={CacheHit} guardBlocked={GuardBlocked} ragScore={RagScore} toolCalled={ToolCalled} booked={Booked} tokens={InputTokens}/{OutputTokens} latencyMs={LatencyMs} status={Status}",
            safeEntry.SessionId,
            safeEntry.RouteTier,
            safeEntry.ModelUsed,
            safeEntry.CacheHit,
            safeEntry.GuardBlocked,
            safeEntry.RagTopScore,
            safeEntry.ToolCalled,
            safeEntry.ConsultationCreated,
            safeEntry.InputTokens,
            safeEntry.OutputTokens,
            safeEntry.LatencyMs,
            safeEntry.Status);

        try
        {
            await cacheStore.PushTraceAsync(AiConsultationDefaults.TraceListKey, safeEntry, 500, cancellationToken);
        }
        catch (Exception exception)
        {
            logger.LogWarning(exception, "Failed to push AI chat trace into cache store.");
        }

        try
        {
            var logsDirectory = Path.Combine(hostEnvironment.ContentRootPath, "logs");
            Directory.CreateDirectory(logsDirectory);
            var filePath = Path.Combine(logsDirectory, $"ai-traces-{DateTime.UtcNow:yyyyMMdd}.jsonl");
            var line = JsonSerializer.Serialize(safeEntry, JsonOptions) + Environment.NewLine;

            await fileWriteLock.WaitAsync(cancellationToken);
            try
            {
                await File.AppendAllTextAsync(filePath, line, cancellationToken);
            }
            finally
            {
                fileWriteLock.Release();
            }
        }
        catch (Exception exception)
        {
            logger.LogWarning(exception, "Failed to append AI trace JSONL log.");
        }
    }
}
