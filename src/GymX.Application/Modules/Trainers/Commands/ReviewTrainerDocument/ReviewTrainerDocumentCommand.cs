using GymX.Application.Modules.Trainers.DTOs.Response;
using GymX.Domain.Common.Models;
using MediatR;

namespace GymX.Application.Modules.Trainers.Commands.ReviewTrainerDocument;

public sealed record ReviewTrainerDocumentCommand(
    Guid DocumentId,
    bool Approve,
    string? RejectionReason
) : IRequest<Result<TrainerDocumentListItemDto>>;
