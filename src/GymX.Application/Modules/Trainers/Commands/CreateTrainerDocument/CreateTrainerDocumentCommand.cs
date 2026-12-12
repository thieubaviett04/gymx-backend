using GymX.Application.Modules.Trainers.DTOs.Response;
using GymX.Domain.Common.Models;
using MediatR;

namespace GymX.Application.Modules.Trainers.Commands.CreateTrainerDocument;

public sealed record CreateTrainerDocumentCommand(
    Guid? AdminSelectedTrainerId,
    bool AutoVerify,
    string DocumentType,
    string DocumentName,
    string IssuingOrganization,
    string? DocumentNumber,
    DateOnly? IssuedDate,
    DateOnly? ExpiryDate,
    string FileUrl
) : IRequest<Result<TrainerDocumentListItemDto>>;
