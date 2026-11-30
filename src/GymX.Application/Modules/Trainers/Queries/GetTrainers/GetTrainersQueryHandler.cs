using GymX.Application.Common.Interfaces.Repositories;
using GymX.Application.Modules.Trainers.DTOs.Response;
using GymX.Domain.Common.Models;
using MediatR;

namespace GymX.Application.Modules.Trainers.Queries.GetTrainers;

public class GetTrainersQueryHandler(ITrainerRepository trainerRepository)
    : IRequestHandler<GetTrainersQuery, Result<List<TrainerListItemDto>>>
{
    public async Task<Result<List<TrainerListItemDto>>> Handle(GetTrainersQuery request, CancellationToken cancellationToken)
    {
        var trainers = await trainerRepository.GetActiveTrainersAsync(request.Search, cancellationToken);
        return Result.Success(trainers);
    }
}
