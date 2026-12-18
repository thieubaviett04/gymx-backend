using GymX.Application.Common.Interfaces;
using GymX.Application.Common.Interfaces.Repositories;
using GymX.Application.Modules.Promotions.DTOs;
using GymX.Domain.Common.Models;
using GymX.Domain.Constants.Packages;
using GymX.Domain.Entities.Packages;
using GymX.Domain.Errors;
using MediatR;

namespace GymX.Application.Modules.Promotions.Commands.CreatePromotion;

public sealed class CreatePromotionCommandHandler(
    IPromotionRepository promotionRepository,
    IUnitOfWork unitOfWork)
    : IRequestHandler<CreatePromotionCommand, Result<PromotionDto>>
{
    public async Task<Result<PromotionDto>> Handle(
        CreatePromotionCommand request,
        CancellationToken cancellationToken)
    {
        var normalizedName = request.Name.Trim();
        if (await promotionRepository.ExistsNameAsync(normalizedName, null, cancellationToken))
        {
            return Result<PromotionDto>.Failure(PromotionErrors.NameAlreadyExists);
        }

        if (!PromotionDiscountType.IsValid(request.DiscountType))
        {
            return Result<PromotionDto>.Failure(PromotionErrors.InvalidDiscountType);
        }

        var normalizedType = PromotionDiscountType.Normalize(request.DiscountType);
        if (request.DiscountValue <= 0m || (normalizedType == PromotionDiscountType.Percent && request.DiscountValue > 100m))
        {
            return Result<PromotionDto>.Failure(PromotionErrors.InvalidDiscountValue);
        }

        var entity = Promotion.Create(normalizedName, normalizedType, request.DiscountValue);
        await promotionRepository.AddAsync(entity, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result<PromotionDto>.Success(new PromotionDto(
            entity.Id,
            entity.Name,
            entity.DiscountType,
            entity.DiscountValue,
            entity.IsActive,
            entity.CreatedDate));
    }
}
