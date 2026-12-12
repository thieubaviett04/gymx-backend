using GymX.Application.Common.Interfaces;
using GymX.Application.Common.Interfaces.Repositories;
using GymX.Domain.Common.Models;
using GymX.Domain.Constants;
using GymX.Domain.Errors;
using MediatR;

namespace GymX.Application.Modules.Trainers.Commands.DeleteTrainerDocument;

public class DeleteTrainerDocumentCommandHandler(
    ICurrentUserService currentUserService,
    ITrainerRepository trainerRepository,
    IUnitOfWork unitOfWork)
    : IRequestHandler<DeleteTrainerDocumentCommand, Result>
{
    public async Task<Result> Handle(
        DeleteTrainerDocumentCommand request,
        CancellationToken cancellationToken)
    {
        var document = await trainerRepository.GetTrackedDocumentByIdAsync(request.DocumentId, cancellationToken);
        if (document is null)
        {
            return Result.Failure(TrainerErrors.DocumentNotFound);
        }

        if (!request.IsAdminScope)
        {
            if (string.IsNullOrEmpty(currentUserService.UserId) || !Guid.TryParse(currentUserService.UserId, out var userId))
            {
                return Result.Failure(
                    Error.Unauthorized("Auth.Unauthorized", "Vui lòng đăng nhập để thực hiện thao tác này."));
            }

            var trainer = await trainerRepository.ResolveTrainerByUserIdAsync(userId, cancellationToken);
            if (trainer is null)
            {
                return Result.Failure(TrainerErrors.NotFound);
            }

            if (document.TrainerId != trainer.Id)
            {
                return Result.Failure(TrainerErrors.DocumentNotOwned);
            }

            if (string.Equals(document.VerificationStatus, VerificationStatus.Verified, StringComparison.OrdinalIgnoreCase))
            {
                return Result.Failure(TrainerErrors.DocumentCannotDeleteReviewed);
            }
        }

        document.MarkDeleted();
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
