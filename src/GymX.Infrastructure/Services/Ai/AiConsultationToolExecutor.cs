using GymX.Application.Common.Interfaces.Ai;
using GymX.Application.Modules.ConsultationRequests.Commands.CreateConsultationRequest;
using GymX.Domain.Constants;
using MediatR;

namespace GymX.Infrastructure.Services.Ai;

public sealed class AiConsultationToolExecutor(
    ISender sender,
    IAiCacheStore cacheStore)
    : IAiToolExecutor
{
    private const string ToolNameCreateConsultation = "create_consultation_request";

    private static readonly GeminiFunctionDeclaration ToolSchema = new(
        ToolNameCreateConsultation,
        "Ghi nhận lịch hẹn tư vấn tại quầy cho khách hàng vãng lai và thông báo tới lễ tân GymX. Chỉ gọi khi khách ĐÃ cung cấp đủ Họ tên và Số điện thoại.",
        new
        {
            type = "object",
            properties = new
            {
                fullName = new { type = "string", description = "Họ và tên đầy đủ của khách hàng" },
                phoneNumber = new { type = "string", description = "Số điện thoại di động Việt Nam (ví dụ: 0912345678)" },
                interestedPackageId = new { type = "string", description = "UUID của gói tập trong <catalog_ids> nếu khách quan tâm cụ thể" },
                interestedTrainerId = new { type = "string", description = "UUID của HLV trong <catalog_ids> nếu khách quan tâm cụ thể" },
                preferredTimeSlot = new { type = "string", description = "Khung giờ liên hệ: MORNING, AFTERNOON, EVENING hoặc FLEXIBLE" },
                summaryNote = new { type = "string", description = "Tóm tắt ngắn mục tiêu, kinh nghiệm tập hoặc giờ dự kiến ghé quầy, bắt đầu bằng [Trợ lý AI]" }
            },
            required = new[] { "fullName", "phoneNumber", "summaryNote" }
        });

    public GeminiFunctionDeclaration CreateConsultationToolDeclaration => ToolSchema;

    public bool CanHandle(string toolName) =>
        string.Equals(toolName, ToolNameCreateConsultation, StringComparison.OrdinalIgnoreCase);

    public async Task<AiToolExecutionResult> ExecuteAsync(
        string sessionId,
        bool alreadyBookedInSession,
        GeminiToolCall toolCall,
        CancellationToken cancellationToken = default)
    {
        if (alreadyBookedInSession)
        {
            return new AiToolExecutionResult(
                false,
                new { success = false, message = "Phiên chat này đã ghi nhận lịch hẹn trước đó. Không tạo phiếu trùng lặp." },
                null);
        }

        var args = toolCall.Arguments;
        var command = new CreateConsultationRequestCommand(
            GetStringArg(args, "fullName"),
            GetStringArg(args, "phoneNumber"),
            null,
            ParseNullableGuid(GetStringArg(args, "interestedPackageId")),
            ParseNullableGuid(GetStringArg(args, "interestedTrainerId")),
            NormalizeTimeSlot(GetStringArg(args, "preferredTimeSlot")),
            BuildConsultationNote(GetStringArg(args, "summaryNote")));

        var createResult = await sender.Send(command, cancellationToken);
        if (!createResult.IsSuccess)
        {
            return new AiToolExecutionResult(
                false,
                new
                {
                    success = false,
                    errorCode = createResult.Error.Code,
                    message = createResult.Error.Description
                },
                null);
        }

        await cacheStore.SetAsync(
            $"{AiConsultationDefaults.BookedSessionKeyPrefix}{sessionId}",
            true,
            TimeSpan.FromMinutes(AiConsultationDefaults.SessionBookingMinutes),
            cancellationToken);

        return new AiToolExecutionResult(
            true,
            new
            {
                success = true,
                requestCode = createResult.Value.RequestCode,
                fullName = createResult.Value.FullName,
                phoneNumber = createResult.Value.PhoneNumber,
                interestedPackageName = createResult.Value.InterestedPackageName,
                interestedTrainerName = createResult.Value.InterestedTrainerName
            },
            createResult.Value);
    }

    private static string GetStringArg(IReadOnlyDictionary<string, object?> args, string key) =>
        args.TryGetValue(key, out var raw) && raw is not null ? raw.ToString()?.Trim() ?? string.Empty : string.Empty;

    private static Guid? ParseNullableGuid(string raw) =>
        Guid.TryParse(raw, out var parsed) && parsed != Guid.Empty ? parsed : null;

    private static string NormalizeTimeSlot(string raw)
    {
        var upper = raw.Trim().ToUpperInvariant();
        return ConsultationTimeSlot.IsValid(upper) ? upper : ConsultationTimeSlot.Flexible;
    }

    private static string BuildConsultationNote(string summary)
    {
        if (string.IsNullOrWhiteSpace(summary))
        {
            return "[Trợ lý AI] Khách đặt lịch hẹn tư vấn qua Trợ lý AI.";
        }

        var trimmed = summary.Trim();
        return trimmed.StartsWith("[Trợ lý AI]", StringComparison.OrdinalIgnoreCase)
            ? trimmed
            : $"[Trợ lý AI] {trimmed}";
    }
}
