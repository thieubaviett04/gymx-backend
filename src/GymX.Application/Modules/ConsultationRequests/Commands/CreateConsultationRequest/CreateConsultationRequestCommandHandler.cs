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

public sealed class CreateConsultationRequestCommandHandler(
    IConsultationRequestRepository consultationRepository,
    INotificationService notificationService,
    IUnitOfWork unitOfWork)
    : IRequestHandler<CreateConsultationRequestCommand, Result<ConsultationRequestDto>>
{
    public async Task<Result<ConsultationRequestDto>> Handle(
        CreateConsultationRequestCommand request,
        CancellationToken cancellationToken)
    {
        var phoneResult = ConsultationRequest.NormalizeAndValidatePhone(request.PhoneNumber);
        if (!phoneResult.IsSuccess)
        {
            return Result.Failure<ConsultationRequestDto>(phoneResult.Error);
        }

        var utcNow = DateTime.UtcNow;
        var scheduleResult = ConsultationRequest.ResolveSchedule(
            request.AppointmentAt,
            request.PreferredTimeSlot,
            utcNow);
        if (!scheduleResult.IsSuccess)
        {
            return Result.Failure<ConsultationRequestDto>(scheduleResult.Error);
        }

        var normalizedPhone = phoneResult.Value;
        var (appointmentAtUtc, normalizedTimeSlot) = scheduleResult.Value;

        if (await consultationRepository.HasRecentByPhoneAsync(normalizedPhone, utcNow.AddMinutes(-5), cancellationToken))
        {
            return Result.Failure<ConsultationRequestDto>(ConsultationErrors.DuplicateRecentRequest);
        }

        var packageName = request.InterestedPackageId is { } pkgId && pkgId != Guid.Empty
            ? await consultationRepository.GetActivePackageNameAsync(pkgId, cancellationToken)
            : null;

        var trainerName = request.InterestedTrainerId is { } trainerId && trainerId != Guid.Empty
            ? await consultationRepository.GetActiveTrainerNameAsync(trainerId, cancellationToken)
            : null;

        var createdId = await CreateWithRetryAsync(
            request,
            normalizedPhone,
            packageName,
            trainerName,
            normalizedTimeSlot,
            appointmentAtUtc,
            utcNow.AddHours(7),
            cancellationToken);

        if (createdId == Guid.Empty)
        {
            return Result.Failure<ConsultationRequestDto>(ConsultationErrors.CreateFailed);
        }

        var detail = await consultationRepository.GetDetailByIdAsync(createdId, cancellationToken);
        if (detail is null)
        {
            return Result.Failure<ConsultationRequestDto>(ConsultationErrors.NotFound);
        }

        await NotifyReceptionAsync(detail, cancellationToken);
        return Result.Success(detail);
    }

    private async Task<Guid> CreateWithRetryAsync(
        CreateConsultationRequestCommand request,
        string normalizedPhone,
        string? packageName,
        string? trainerName,
        string normalizedTimeSlot,
        DateTime? appointmentAtUtc,
        DateTime nowVn,
        CancellationToken cancellationToken)
    {
        const int maxRetryAttempts = 3;
        for (var attempt = 0; attempt < maxRetryAttempts; attempt++)
        {
            var nextCode = await consultationRepository.GenerateNextCodeAsync(nowVn, cancellationToken);
            var consultation = ConsultationRequest.Create(
                nextCode,
                request.FullName,
                normalizedPhone,
                request.Email,
                request.InterestedPackageId,
                packageName,
                request.InterestedTrainerId,
                trainerName,
                normalizedTimeSlot,
                appointmentAtUtc,
                request.Note,
                request.Source ?? ConsultationSource.Website);

            try
            {
                await consultationRepository.AddAsync(consultation, cancellationToken);
                await unitOfWork.SaveChangesAsync(cancellationToken);
                return consultation.Id;
            }
            catch (UniqueConstraintException) when (attempt < maxRetryAttempts - 1)
            {
                consultationRepository.Delete(consultation);
            }
        }

        return Guid.Empty;
    }

    private async Task NotifyReceptionAsync(
        ConsultationRequestDto detail,
        CancellationToken cancellationToken)
    {
        var interestSuffix = !string.IsNullOrWhiteSpace(detail.InterestedPackageName)
            ? $" quan tâm gói \"{detail.InterestedPackageName}\""
            : !string.IsNullOrWhiteSpace(detail.InterestedTrainerName)
            ? $" quan tâm huấn luyện viên {detail.InterestedTrainerName}"
            : string.Empty;

        var appointmentSuffix = detail.AppointmentAt.HasValue
            ? $" lúc {detail.AppointmentAt.Value.AddHours(7):HH:mm dd/MM/yyyy}"
            : string.Empty;

        var notifyContent = $"Khách {detail.FullName} ({detail.PhoneNumber}){interestSuffix} vừa đặt lịch hẹn tư vấn{appointmentSuffix} ({detail.RequestCode}).";

        var sent = await notificationService.SendToRoleAsync(
            RoleCode.Receptionist,
            "Lịch hẹn tư vấn mới",
            notifyContent,
            NotificationType.Consultation,
            cancellationToken);

        if (sent.Count == 0)
        {
            await notificationService.SendToRoleAsync(
                RoleCode.Admin,
                "Lịch hẹn tư vấn mới",
                notifyContent,
                NotificationType.Consultation,
                cancellationToken);
        }
    }
}
