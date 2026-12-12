using GymX.Application.Common.Interfaces;
using GymX.Application.Common.Interfaces.Repositories;
using GymX.Application.Modules.Trainers.DTOs.Response;
using GymX.Domain.Common.Models;
using GymX.Domain.Errors;
using MediatR;

namespace GymX.Application.Modules.Trainers.Queries.GetTrainerDocuments;

public class GetTrainerDocumentsQueryHandler(
    ICurrentUserService currentUserService,
    ITrainerRepository trainerRepository)
    : IRequestHandler<GetTrainerDocumentsQuery, Result<TrainerDocumentsPageDto>>
{
    public async Task<Result<TrainerDocumentsPageDto>> Handle(
        GetTrainerDocumentsQuery request,
        CancellationToken cancellationToken)
    {
        Guid? targetTrainerId = request.TrainerId;

        if (!request.IsAdminScope)
        {
            if (string.IsNullOrEmpty(currentUserService.UserId) || !Guid.TryParse(currentUserService.UserId, out var userId))
            {
                return Result.Failure<TrainerDocumentsPageDto>(
                    Error.Unauthorized("Auth.Unauthorized", "Vui lòng đăng nhập để thực hiện thao tác này."));
            }

            var trainer = await trainerRepository.ResolveTrainerByUserIdAsync(userId, cancellationToken);
            if (trainer is null)
            {
                return Result.Failure<TrainerDocumentsPageDto>(TrainerErrors.NotFound);
            }

            targetTrainerId = trainer.Id;
        }

        var result = await trainerRepository.GetTrainerDocumentsPagedAsync(
            targetTrainerId,
            request.Search,
            request.DocumentType,
            request.Status,
            request.PageIndex,
            request.PageSize,
            cancellationToken);

        return Result.Success(result);
    }
}
