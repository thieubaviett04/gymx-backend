using System.Globalization;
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
        "Ghi nhận lịch hẹn tư vấn tại quầy cho khách hàng và thông báo tới lễ tân GymX. Chỉ gọi khi khách ĐÃ cung cấp đủ Họ tên, Số điện thoại và Ngày giờ hẹn ghé quầy.",
        new
        {
            type = "object",
            properties = new
            {
                fullName = new { type = "string", description = "Họ và tên đầy đủ của khách hàng" },
                phoneNumber = new { type = "string", description = "Số điện thoại di động Việt Nam (ví dụ: 0912345678)" },
                email = new { type = "string", description = "Địa chỉ email của khách hàng nếu khách có cung cấp (không bắt buộc)" },
                appointmentAt = new { type = "string", description = "Ngày và giờ khách hẹn đến quầy theo giờ Việt Nam UTC+7, định dạng ISO-8601 (ví dụ: 2026-12-19T18:00:00+07:00), bắt buộc trong khung giờ mở cửa 05:30–22:30" },
                interestedPackageId = new { type = "string", description = "UUID của gói tập trong <catalog_ids> nếu khách quan tâm cụ thể" },
                interestedTrainerId = new { type = "string", description = "UUID của HLV trong <catalog_ids> nếu khách quan tâm cụ thể" },
                summaryNote = new { type = "string", description = "Tóm tắt ngắn mục tiêu, kinh nghiệm tập hoặc yêu cầu tư vấn của khách" }
            },
            required = new[] { "fullName", "phoneNumber", "appointmentAt", "summaryNote" }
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
        var appointmentAtRaw = GetStringArg(args, "appointmentAt");
        var appointmentAtUtc = ParseAppointmentAtToUtc(appointmentAtRaw);
        if (!appointmentAtUtc.HasValue)
        {
            return new AiToolExecutionResult(
                false,
                new
                {
                    success = false,
                    errorCode = "Consultation.InvalidAppointmentAt",
                    message = "Chưa có ngày giờ hẹn hợp lệ. Hãy hỏi khách ngày và giờ cụ thể muốn ghé quầy (trong khung giờ mở cửa 05:30–22:30) rồi gọi lại tool với định dạng ISO-8601 kèm +07:00."
                },
                null);
        }

        var emailArg = GetStringArg(args, "email");
        var command = new CreateConsultationRequestCommand(
            GetStringArg(args, "fullName"),
            GetStringArg(args, "phoneNumber"),
            string.IsNullOrWhiteSpace(emailArg) ? null : emailArg,
            ParseNullableGuid(GetStringArg(args, "interestedPackageId")),
            ParseNullableGuid(GetStringArg(args, "interestedTrainerId")),
            null,
            BuildConsultationNote(GetStringArg(args, "summaryNote")),
            appointmentAtUtc.Value,
            ConsultationSource.AiAssistant);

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

        var formattedAppointmentVn = createResult.Value.AppointmentAt.HasValue
            ? createResult.Value.AppointmentAt.Value.AddHours(7).ToString("HH:mm dd/MM/yyyy")
            : null;

        return new AiToolExecutionResult(
            true,
            new
            {
                success = true,
                requestCode = createResult.Value.RequestCode,
                fullName = createResult.Value.FullName,
                phoneNumber = createResult.Value.PhoneNumber,
                email = createResult.Value.Email,
                appointmentAt = formattedAppointmentVn,
                interestedPackageName = createResult.Value.InterestedPackageName,
                interestedTrainerName = createResult.Value.InterestedTrainerName
            },
            createResult.Value);
    }

    private static string GetStringArg(IReadOnlyDictionary<string, object?> args, string key) =>
        args.TryGetValue(key, out var raw) && raw is not null ? raw.ToString()?.Trim() ?? string.Empty : string.Empty;

    private static Guid? ParseNullableGuid(string raw) =>
        Guid.TryParse(raw, out var parsed) && parsed != Guid.Empty ? parsed : null;

    private static DateTime? ParseAppointmentAtToUtc(string raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return null;
        }

        var trimmed = raw.Trim();
        var hasExplicitOffset = trimmed.EndsWith("Z", StringComparison.OrdinalIgnoreCase)
            || trimmed.Contains('+')
            || (trimmed.Length > 10 && trimmed[10..].Contains('-'));

        if (hasExplicitOffset && DateTimeOffset.TryParse(
                trimmed,
                CultureInfo.InvariantCulture,
                DateTimeStyles.RoundtripKind,
                out var parsedOffset))
        {
            return parsedOffset.UtcDateTime;
        }

        if (DateTime.TryParse(
                trimmed,
                CultureInfo.InvariantCulture,
                DateTimeStyles.None,
                out var parsedLocalVn))
        {
            return DateTime.SpecifyKind(parsedLocalVn.AddHours(-7), DateTimeKind.Utc);
        }

        return null;
    }

    private static string BuildConsultationNote(string summary)
    {
        if (string.IsNullOrWhiteSpace(summary))
        {
            return "Đặt lịch hẹn tư vấn qua Trợ lý AI.";
        }

        var trimmed = summary.Trim();
        const string legacyPrefix = "[Trợ lý AI]";
        return trimmed.StartsWith(legacyPrefix, StringComparison.OrdinalIgnoreCase)
            ? trimmed[legacyPrefix.Length..].Trim()
            : trimmed;
    }
}
