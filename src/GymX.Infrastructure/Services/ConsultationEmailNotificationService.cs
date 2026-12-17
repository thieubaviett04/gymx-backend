using System.Globalization;
using GymX.Application.Common.Interfaces;
using GymX.Application.Common.Templates;
using GymX.Application.Modules.ConsultationRequests.DTOs.Response;
using GymX.Domain.Constants;
using GymX.Infrastructure.Options;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace GymX.Infrastructure.Services;

public sealed class ConsultationEmailNotificationService(
    IEmailService emailService,
    IOptions<DigitalSigningOptions> options,
    ILogger<ConsultationEmailNotificationService> logger)
    : IConsultationEmailNotificationService
{
    private static readonly CultureInfo VietnamCulture = new("vi-VN");
    private readonly DigitalSigningOptions _options = options.Value;

    public async Task<bool> SendStatusNotificationAsync(
        ConsultationRequestDto consultation,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(consultation.Email))
        {
            return false;
        }

        var normalizedStatus = ConsultationStatus.Normalize(consultation.Status);
        if (normalizedStatus != ConsultationStatus.Confirmed && normalizedStatus != ConsultationStatus.Rejected)
        {
            return false;
        }

        var isConfirmed = normalizedStatus == ConsultationStatus.Confirmed;
        var subject = isConfirmed
            ? "[GymX] Xác nhận lịch hẹn tư vấn"
            : "[GymX] Cập nhật lịch hẹn tư vấn";

        var appointmentDisplay = consultation.AppointmentAt.HasValue
            ? consultation.AppointmentAt.Value.AddHours(7).ToString("HH:mm · dd/MM/yyyy", VietnamCulture)
            : null;

        var parts = new List<string> { "GymX" };
        if (!string.IsNullOrWhiteSpace(_options.OrganizationAddress))
        {
            parts.Add(_options.OrganizationAddress.Trim());
        }
        if (!string.IsNullOrWhiteSpace(_options.OrganizationHotline))
        {
            parts.Add($"Hotline: {_options.OrganizationHotline.Trim()}");
        }

        var htmlBody = EmailTemplates.BuildConsultationStatusEmail(
            recipientName: consultation.FullName,
            isConfirmed: isConfirmed,
            requestCode: consultation.RequestCode,
            appointmentDisplay: appointmentDisplay,
            packageName: consultation.InterestedPackageName,
            trainerName: consultation.InterestedTrainerName,
            address: _options.OrganizationAddress,
            hotline: _options.OrganizationHotline,
            organizationFooter: string.Join(" · ", parts));

        try
        {
            return await emailService.SendEmailAsync(
                consultation.Email.Trim(),
                subject,
                htmlBody,
                cancellationToken);
        }
        catch (Exception ex)
        {
            logger.LogWarning(
                ex,
                "Failed to send consultation status email for {RequestCode} to {Email}.",
                consultation.RequestCode,
                consultation.Email);
            return false;
        }
    }
}
