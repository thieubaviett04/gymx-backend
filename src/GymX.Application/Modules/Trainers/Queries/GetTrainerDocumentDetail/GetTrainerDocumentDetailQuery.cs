using GymX.Application.Modules.Trainers.DTOs.Response;
using GymX.Domain.Common.Models;
using MediatR;

namespace GymX.Application.Modules.Trainers.Queries.GetTrainerDocumentDetail;

public sealed record GetTrainerDocumentDetailQuery(
    Guid DocumentId,
    bool IsAdminScope
) : IRequest<Result<TrainerDocumentListItemDto>>;
