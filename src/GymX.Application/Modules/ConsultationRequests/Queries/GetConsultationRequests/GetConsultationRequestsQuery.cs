using GymX.Application.Modules.ConsultationRequests.DTOs.Response;
using GymX.Domain.Common.Models;
using MediatR;

namespace GymX.Application.Modules.ConsultationRequests.Queries.GetConsultationRequests;

public record GetConsultationRequestsQuery(
    string? Search,
    string? Status,
    int PageIndex = 1,
    int PageSize = 10) : IRequest<Result<ConsultationPagedResponseDto>>;
