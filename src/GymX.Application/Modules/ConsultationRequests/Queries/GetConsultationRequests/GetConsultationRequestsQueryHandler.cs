using GymX.Application.Common.Interfaces.Repositories;
using GymX.Application.Modules.ConsultationRequests.DTOs.Response;
using GymX.Domain.Common.Models;
using MediatR;

namespace GymX.Application.Modules.ConsultationRequests.Queries.GetConsultationRequests;

public class GetConsultationRequestsQueryHandler(IConsultationRequestRepository consultationRepository)
    : IRequestHandler<GetConsultationRequestsQuery, Result<ConsultationPagedResponseDto>>
{
    public async Task<Result<ConsultationPagedResponseDto>> Handle(
        GetConsultationRequestsQuery request,
        CancellationToken cancellationToken)
    {
        var paged = await consultationRepository.GetPagedAsync(
            request.Search,
            request.Status,
            request.PageIndex,
            request.PageSize,
            cancellationToken);

        return Result.Success(paged);
    }
}
