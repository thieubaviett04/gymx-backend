using GymX.Application.Common.Interfaces;
using GymX.Application.Common.Interfaces.Repositories;
using GymX.Application.Modules.Trainers.DTOs.Response;
using GymX.Domain.Common.Models;
using GymX.Domain.Errors;
using MediatR;

namespace GymX.Application.Modules.Trainers.Queries.GetMyTrainerOverview;

public class GetMyTrainerOverviewQueryHandler(
    ICurrentUserService currentUserService,
    ITrainerRepository trainerRepository)
    : IRequestHandler<GetMyTrainerOverviewQuery, Result<TrainerOverviewDto>>
{
    public async Task<Result<TrainerOverviewDto>> Handle(GetMyTrainerOverviewQuery request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrEmpty(currentUserService.UserId) || !Guid.TryParse(currentUserService.UserId, out var userId))
        {
            return Result.Failure<TrainerOverviewDto>(Error.Unauthorized("Auth.Unauthorized", "Vui lòng đăng nhập để thực hiện thao tác này."));
        }

        var overview = await trainerRepository.GetMyOverviewAsync(userId, cancellationToken);
        if (overview is null)
        {
            return Result.Failure<TrainerOverviewDto>(TrainerErrors.NotFound);
        }

        return Result.Success(overview);
    }
}
