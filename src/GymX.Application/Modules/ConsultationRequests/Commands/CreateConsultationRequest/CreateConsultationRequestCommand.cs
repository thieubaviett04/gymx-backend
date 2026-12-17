using GymX.Application.Modules.ConsultationRequests.DTOs.Request;
using GymX.Application.Modules.ConsultationRequests.DTOs.Response;
using GymX.Domain.Common.Models;
using MediatR;

namespace GymX.Application.Modules.ConsultationRequests.Commands.CreateConsultationRequest;

public record CreateConsultationRequestCommand(
    string FullName,
    string PhoneNumber,
    string? Email,
    Guid? InterestedPackageId,
    Guid? InterestedTrainerId,
    string? PreferredTimeSlot,
    string? Note,
    DateTime? AppointmentAt = null,
    string? Source = null) : IRequest<Result<ConsultationRequestDto>>
{
    public static CreateConsultationRequestCommand FromPayload(CreateConsultationRequestPayload payload) =>
        new(
            payload.FullName,
            payload.PhoneNumber,
            payload.Email,
            payload.InterestedPackageId,
            payload.InterestedTrainerId,
            payload.PreferredTimeSlot,
            payload.Note,
            payload.AppointmentAt,
            payload.Source);
}
