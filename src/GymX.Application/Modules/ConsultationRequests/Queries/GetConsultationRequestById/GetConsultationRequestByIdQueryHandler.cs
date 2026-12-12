using GymX.Application.Common.Interfaces.Repositories;
using GymX.Application.Modules.ConsultationRequests.DTOs.Response;
using GymX.Domain.Common.Models;
using GymX.Domain.Errors;
using MediatR;

namespace GymX.Application.Modules.ConsultationRequests.Queries.GetConsultationRequestById;

public class GetConsultationRequestByIdQueryHandler(IConsultationRequestRepository consultationRepository)
    : IRequestHandler<GetConsultationRequestByIdQuery, Result<ConsultationRequestDto>>
{
    public async Task<Result<ConsultationRequestDto>> Handle(
        GetConsultationRequestByIdQuery request,
        CancellationToken cancellationToken)
    {
        var detail = await consultationRepository.GetDetailByIdAsync(request.Id, cancellationToken);
        return detail is null
            ? Result.Failure<ConsultationRequestDto>(ConsultationErrors.NotFound)
            : Result.Success(detail);
    }
}
