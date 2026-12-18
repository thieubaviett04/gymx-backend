using GymX.Domain.Common.Models;
using MediatR;

namespace GymX.Application.Modules.Promotions.Commands.DeletePromotion;

public sealed record DeletePromotionCommand(Guid Id) : IRequest<Result>;
