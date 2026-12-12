using GymX.Domain.Common.Models;
using MediatR;

namespace GymX.Application.Modules.Trainers.Commands.DeleteTrainerDocument;

public sealed record DeleteTrainerDocumentCommand(
    Guid DocumentId,
    bool IsAdminScope
) : IRequest<Result>;
