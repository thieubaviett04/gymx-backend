using GymX.Application.Common.Interfaces;
using GymX.Application.Common.Interfaces.Repositories;
using GymX.Application.Modules.Trainers.DTOs.Response;
using GymX.Domain.Common.Models;
using GymX.Domain.Errors;
using MediatR;

namespace GymX.Application.Modules.Trainers.Queries.GetMyTrainerClients;

public class GetMyTrainerClientsQueryHandler(
    ICurrentUserService currentUserService,
    ITrainerRepository trainerRepository)
    : IRequestHandler<GetMyTrainerClientsQuery, Result<TrainerClientsPageDto>>
{
    public async Task<Result<TrainerClientsPageDto>> Handle(GetMyTrainerClientsQuery request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrEmpty(currentUserService.UserId) || !Guid.TryParse(currentUserService.UserId, out var userId))
        {
            return Result.Failure<TrainerClientsPageDto>(Error.Unauthorized("Auth.Unauthorized", "Vui lòng đăng nhập để thực hiện thao tác này."));
        }

        var result = await trainerRepository.GetMyClientsPagedAsync(
            userId,
            request.Search,
            request.Status,
            request.PageIndex,
            request.PageSize,
            cancellationToken);

        if (result is null)
        {
            return Result.Failure<TrainerClientsPageDto>(TrainerErrors.NotFound);
        }

        return Result.Success(result);
    }
}
