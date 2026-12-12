using GymX.Application.Modules.ConsultationRequests.DTOs.Response;
using GymX.Domain.Common.Models;
using MediatR;

namespace GymX.Application.Modules.ConsultationRequests.Queries.GetConsultationRequestById;

public record GetConsultationRequestByIdQuery(Guid Id) : IRequest<Result<ConsultationRequestDto>>;
