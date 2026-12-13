using System.Text.RegularExpressions;
using GymX.Application.Common.Exceptions;
using GymX.Application.Common.Interfaces;
using GymX.Application.Common.Interfaces.Repositories;
using GymX.Application.Modules.ConsultationRequests.DTOs.Response;
using GymX.Domain.Common.Models;
using GymX.Domain.Constants;
using GymX.Domain.Entities.Members;
using GymX.Domain.Errors;
using MediatR;

namespace GymX.Application.Modules.ConsultationRequests.Commands.CreateConsultationRequest;

public partial class CreateConsultationRequestCommandHandler(
    IConsultationRequestRepository consultationRepository,
    INotificationService notificationService,
    IUnitOfWork unitOfWork)
    : IRequestHandler<CreateConsultationRequestCommand, Result<ConsultationRequestDto>>
{
    [GeneratedRegex(@"^0[35789]\d{8}$")]
    private static partial Regex VnPhoneRegex();

    private static string NormalizePhoneNumber(string rawPhone)
    {
        var cleaned = rawPhone.Trim()
            .Replace(" ", string.Empty)
            .Replace(".", string.Empty)
            .Replace("-", string.Empty);

        if (cleaned.StartsWith("+84", StringComparison.Ordinal))
        {
            cleaned = "0" + cleaned[3..];
        }
        else if (cleaned.StartsWith("84", StringComparison.Ordinal) && cleaned.Length == 11)
        {
            cleaned = "0" + cleaned[2..];
        }

        return cleaned;
    }

    public async Task<Result<ConsultationRequestDto>> Handle(
        CreateConsultationRequestCommand request,
        CancellationToken cancellationToken)
    {
        var normalizedPhone = NormalizePhoneNumber(request.PhoneNumber);
        if (!VnPhoneRegex().IsMatch(normalizedPhone))
        {
            return Result.Failure<ConsultationRequestDto>(
                Error.Validation("Consultation.InvalidPhoneNumber", "Số điện thoại phải đúng định dạng di động Việt Nam (10 chữ số, bắt đầu bằng 03, 05, 07, 08 hoặc 09)."));
        }

        var normalizedTimeSlot = string.IsNullOrWhiteSpace(request.PreferredTimeSlot)
            ? ConsultationTimeSlot.Flexible
            : request.PreferredTimeSlot.Trim().ToUpperInvariant();

        if (!ConsultationTimeSlot.IsValid(normalizedTimeSlot))
        {
            return Result.Failure<ConsultationRequestDto>(ConsultationErrors.InvalidTimeSlot);
        }

        var fiveMinutesAgoUtc = DateTime.UtcNow.AddMinutes(-5);
        var hasRecentDuplicate = await consultationRepository.HasRecentByPhoneAsync(
            normalizedPhone,
            fiveMinutesAgoUtc,
            cancellationToken);

        if (hasRecentDuplicate)
        {
            return Result.Failure<ConsultationRequestDto>(ConsultationErrors.DuplicateRecentRequest);
        }

        string? packageName = null;
        if (request.InterestedPackageId.HasValue && request.InterestedPackageId.Value != Guid.Empty)
        {
            packageName = await consultationRepository.GetActivePackageNameAsync(
                request.InterestedPackageId.Value,
                cancellationToken);
        }

        string? trainerName = null;
        if (request.InterestedTrainerId.HasValue && request.InterestedTrainerId.Value != Guid.Empty)
        {
            trainerName = await consultationRepository.GetActiveTrainerNameAsync(
                request.InterestedTrainerId.Value,
                cancellationToken);
        }

        var nowVn = DateTime.UtcNow.AddHours(7);
        var createdId = Guid.Empty;

        const int maxRetryAttempts = 3;
        for (var attempt = 0; attempt < maxRetryAttempts; attempt++)
        {
            var nextCode = await consultationRepository.GenerateNextCodeAsync(nowVn, cancellationToken);
            var consultation = ConsultationRequest.Create(
                nextCode,
                request.FullName.Trim(),
                normalizedPhone,
                string.IsNullOrWhiteSpace(request.Email) ? null : request.Email.Trim(),
                string.IsNullOrEmpty(packageName) ? null : request.InterestedPackageId,
                packageName,
                string.IsNullOrEmpty(trainerName) ? null : request.InterestedTrainerId,
                trainerName,
                normalizedTimeSlot,
                string.IsNullOrWhiteSpace(request.Note) ? null : request.Note.Trim());

            try
            {
                await consultationRepository.AddAsync(consultation, cancellationToken);
                await unitOfWork.SaveChangesAsync(cancellationToken);
                createdId = consultation.Id;
                break;
            }
            catch (UniqueConstraintException) when (attempt < maxRetryAttempts - 1)
            {
                consultationRepository.Delete(consultation);
            }
        }

        if (createdId == Guid.Empty)
        {
            return Result.Failure<ConsultationRequestDto>(
                Error.Failure("Consultation.CreateFailed", "Không thể ghi nhận yêu cầu tư vấn lúc này. Vui lòng thử lại."));
        }

        var detail = await consultationRepository.GetDetailByIdAsync(createdId, cancellationToken);
        if (detail is null)
        {
            return Result.Failure<ConsultationRequestDto>(ConsultationErrors.NotFound);
        }

        var interestSuffix = !string.IsNullOrWhiteSpace(detail.InterestedPackageName)
            ? $" quan tâm gói \"{detail.InterestedPackageName}\""
            : !string.IsNullOrWhiteSpace(detail.InterestedTrainerName)
            ? $" quan tâm HLV {detail.InterestedTrainerName}"
            : string.Empty;

        var notifyContent = $"Khách {detail.FullName} ({detail.PhoneNumber}){interestSuffix} vừa đặt lịch hẹn tư vấn ({detail.RequestCode}).";

        var receptionistNotifications = await notificationService.SendToRoleAsync(
            RoleCode.Receptionist,
            "Lịch hẹn tư vấn mới",
            notifyContent,
            NotificationType.Consultation,
            cancellationToken);

        if (receptionistNotifications.Count == 0)
        {
            await notificationService.SendToRoleAsync(
                RoleCode.Admin,
                "Lịch hẹn tư vấn mới",
                notifyContent,
                NotificationType.Consultation,
                cancellationToken);
        }

        return Result.Success(detail);
    }
}
