using GymX.Application.Common.Interfaces;
using GymX.Application.Common.Interfaces.Repositories;
using GymX.Application.Modules.Trainers.DTOs.Response;
using GymX.Domain.Common.Models;
using GymX.Domain.Errors;
using MediatR;

namespace GymX.Application.Modules.Trainers.Queries.GetTrainerDocumentDetail;

public class GetTrainerDocumentDetailQueryHandler(
    ICurrentUserService currentUserService,
    ITrainerRepository trainerRepository)
    : IRequestHandler<GetTrainerDocumentDetailQuery, Result<TrainerDocumentListItemDto>>
{
    public async Task<Result<TrainerDocumentListItemDto>> Handle(
        GetTrainerDocumentDetailQuery request,
        CancellationToken cancellationToken)
    {
        var detail = await trainerRepository.GetTrainerDocumentDetailAsync(request.DocumentId, cancellationToken);
        if (detail is null)
        {
            return Result.Failure<TrainerDocumentListItemDto>(TrainerErrors.DocumentNotFound);
        }

        if (!request.IsAdminScope)
        {
            if (string.IsNullOrEmpty(currentUserService.UserId) || !Guid.TryParse(currentUserService.UserId, out var userId))
            {
                return Result.Failure<TrainerDocumentListItemDto>(
                    Error.Unauthorized("Auth.Unauthorized", "Vui lòng đăng nhập để thực hiện thao tác này."));
            }

            var trainer = await trainerRepository.ResolveTrainerByUserIdAsync(userId, cancellationToken);
            if (trainer is null)
            {
                return Result.Failure<TrainerDocumentListItemDto>(TrainerErrors.NotFound);
            }

            if (detail.TrainerId != trainer.Id)
            {
                return Result.Failure<TrainerDocumentListItemDto>(TrainerErrors.DocumentNotOwned);
            }
        }

        return Result.Success(detail);
    }
}
