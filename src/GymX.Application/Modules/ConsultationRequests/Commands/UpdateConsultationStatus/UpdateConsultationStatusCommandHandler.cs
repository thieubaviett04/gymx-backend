using GymX.Application.Common.Interfaces;
using GymX.Application.Common.Interfaces.Repositories;
using GymX.Application.Modules.ConsultationRequests.DTOs.Response;
using GymX.Domain.Common.Models;
using GymX.Domain.Constants;
using GymX.Domain.Errors;
using MediatR;

namespace GymX.Application.Modules.ConsultationRequests.Commands.UpdateConsultationStatus;

public class UpdateConsultationStatusCommandHandler(
    IConsultationRequestRepository consultationRepository,
    IConsultationEmailNotificationService consultationEmailService,
    IUnitOfWork unitOfWork)
    : IRequestHandler<UpdateConsultationStatusCommand, Result<ConsultationRequestDto>>
{
    public async Task<Result<ConsultationRequestDto>> Handle(
        UpdateConsultationStatusCommand request,
        CancellationToken cancellationToken)
    {
        var normalizedStatus = ConsultationStatus.Normalize(request.Status);
        if (!ConsultationStatus.IsValid(normalizedStatus))
        {
            return Result.Failure<ConsultationRequestDto>(ConsultationErrors.InvalidStatus);
        }

        var consultation = await consultationRepository.GetByIdAsync(request.Id, cancellationToken);
        if (consultation is null || consultation.IsDeleted)
        {
            return Result.Failure<ConsultationRequestDto>(ConsultationErrors.NotFound);
        }

        var (actorEmployeeId, actorName) = await consultationRepository.ResolveActorEmployeeAsync(
            request.ActorUserId,
            cancellationToken);

        consultation.UpdateConsultation(
            normalizedStatus,
            actorEmployeeId,
            actorName,
            request.StaffNote);

        consultationRepository.Update(consultation);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        var detail = await consultationRepository.GetDetailByIdAsync(consultation.Id, cancellationToken);
        if (detail is null)
        {
            return Result.Failure<ConsultationRequestDto>(ConsultationErrors.NotFound);
        }

        if (!string.IsNullOrWhiteSpace(detail.Email) &&
            (normalizedStatus == ConsultationStatus.Confirmed || normalizedStatus == ConsultationStatus.Rejected))
        {
            detail.EmailNotificationSent = await consultationEmailService.SendStatusNotificationAsync(
                detail,
                cancellationToken);
        }

        return Result.Success(detail);
    }
}
