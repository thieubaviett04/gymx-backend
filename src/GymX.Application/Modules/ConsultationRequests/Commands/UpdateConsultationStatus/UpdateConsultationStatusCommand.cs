using GymX.Application.Modules.ConsultationRequests.DTOs.Response;
using GymX.Domain.Common.Models;
using MediatR;

namespace GymX.Application.Modules.ConsultationRequests.Commands.UpdateConsultationStatus;

public record UpdateConsultationStatusCommand(
    Guid Id,
    string Status,
    string? StaffNote,
    Guid ActorUserId) : IRequest<Result<ConsultationRequestDto>>;
