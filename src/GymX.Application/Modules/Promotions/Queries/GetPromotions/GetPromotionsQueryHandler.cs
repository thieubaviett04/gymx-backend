using GymX.Application.Common.Interfaces.Repositories;
using GymX.Application.Modules.Promotions.DTOs;
using GymX.Domain.Common.Models;
using MediatR;

namespace GymX.Application.Modules.Promotions.Queries.GetPromotions;

public sealed class GetPromotionsQueryHandler(
    IPromotionRepository promotionRepository)
    : IRequestHandler<GetPromotionsQuery, Result<IReadOnlyList<PromotionDto>>>
{
    public async Task<Result<IReadOnlyList<PromotionDto>>> Handle(
        GetPromotionsQuery request,
        CancellationToken cancellationToken)
    {
        var items = await promotionRepository.GetActiveListAsync(cancellationToken);
        var dtos = items
            .Select(p => new PromotionDto(
                p.Id,
                p.Name,
                p.DiscountType,
                p.DiscountValue,
                p.IsActive,
                p.CreatedDate))
            .ToList();

        return Result<IReadOnlyList<PromotionDto>>.Success(dtos);
    }
}
