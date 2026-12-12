using GymX.Application.Modules.Trainers.DTOs.Response;
using GymX.Domain.Common.Models;
using MediatR;

namespace GymX.Application.Modules.Trainers.Queries.GetTrainerDocuments;

public sealed record GetTrainerDocumentsQuery(
    bool IsAdminScope,
    Guid? TrainerId,
    string? Search,
    string? DocumentType,
    string? Status,
    int PageIndex = 1,
    int PageSize = 10
) : IRequest<Result<TrainerDocumentsPageDto>>;
