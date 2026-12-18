using GymX.Application.Modules.Promotions.DTOs;
using GymX.Domain.Common.Models;
using MediatR;

namespace GymX.Application.Modules.Promotions.Commands.CreatePromotion;

public sealed record CreatePromotionCommand(
    string Name,
    string DiscountType,
    decimal DiscountValue) : IRequest<Result<PromotionDto>>;
