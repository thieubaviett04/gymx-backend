using GymX.Application.Common.Interfaces;
using GymX.Application.Common.Interfaces.Repositories;
using GymX.Application.Modules.Trainers.DTOs.Response;
using GymX.Domain.Common.Models;
using GymX.Domain.Errors;
using MediatR;

namespace GymX.Application.Modules.Trainers.Queries.GetMyTrainerClientDetail;

public class GetMyTrainerClientDetailQueryHandler(
    ICurrentUserService currentUserService,
    ITrainerRepository trainerRepository)
    : IRequestHandler<GetMyTrainerClientDetailQuery, Result<TrainerClientDetailDto>>
{
    public async Task<Result<TrainerClientDetailDto>> Handle(GetMyTrainerClientDetailQuery request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrEmpty(currentUserService.UserId) || !Guid.TryParse(currentUserService.UserId, out var userId))
        {
            return Result.Failure<TrainerClientDetailDto>(Error.Unauthorized("Auth.Unauthorized", "Vui lòng đăng nhập để thực hiện thao tác này."));
        }

        var detail = await trainerRepository.GetMyClientDetailAsync(userId, request.MemberPackageId, cancellationToken);
        if (detail is null)
        {
            return Result.Failure<TrainerClientDetailDto>(TrainerErrors.ContractNotFound);
        }

        return Result.Success(detail);
    }
}
