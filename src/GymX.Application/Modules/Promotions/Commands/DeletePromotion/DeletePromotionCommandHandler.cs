using GymX.Application.Common.Interfaces;
using GymX.Application.Common.Interfaces.Repositories;
using GymX.Domain.Common.Models;
using GymX.Domain.Errors;
using MediatR;

namespace GymX.Application.Modules.Promotions.Commands.DeletePromotion;

public sealed class DeletePromotionCommandHandler(
    IPromotionRepository promotionRepository,
    IUnitOfWork unitOfWork)
    : IRequestHandler<DeletePromotionCommand, Result>
{
    public async Task<Result> Handle(
        DeletePromotionCommand request,
        CancellationToken cancellationToken)
    {
        var entity = await promotionRepository.GetActiveByIdAsync(request.Id, cancellationToken);
        if (entity is null)
        {
            return Result.Failure(PromotionErrors.NotFound(request.Id));
        }

        entity.SoftDelete();
        promotionRepository.Update(entity);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
