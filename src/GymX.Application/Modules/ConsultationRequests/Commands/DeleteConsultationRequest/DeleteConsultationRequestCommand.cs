using GymX.Domain.Common.Models;
using MediatR;

namespace GymX.Application.Modules.ConsultationRequests.Commands.DeleteConsultationRequest;

public record DeleteConsultationRequestCommand(Guid Id) : IRequest<Result>;
