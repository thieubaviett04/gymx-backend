using GymX.Application.Modules.Promotions.DTOs;
using GymX.Domain.Common.Models;
using MediatR;

namespace GymX.Application.Modules.Promotions.Queries.GetPromotions;

public sealed record GetPromotionsQuery : IRequest<Result<IReadOnlyList<PromotionDto>>>;
