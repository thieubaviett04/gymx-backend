namespace GymX.Application.Modules.Promotions.DTOs;

public sealed record PromotionDto(
    Guid Id,
    string Name,
    string DiscountType,
    decimal DiscountValue,
    bool IsActive,
    DateTime CreatedDate);

public sealed record CreatePromotionRequest(
    string Name,
    string DiscountType,
    decimal DiscountValue);
