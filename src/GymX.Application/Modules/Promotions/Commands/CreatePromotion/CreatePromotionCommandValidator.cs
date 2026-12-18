using FluentValidation;
using GymX.Domain.Constants.Packages;

namespace GymX.Application.Modules.Promotions.Commands.CreatePromotion;

public sealed class CreatePromotionCommandValidator : AbstractValidator<CreatePromotionCommand>
{
    public CreatePromotionCommandValidator()
    {
        RuleFor(x => x.Name)
            .NotEmpty().WithMessage("Tên chương trình khuyến mãi không được để trống.")
            .MaximumLength(150).WithMessage("Tên chương trình khuyến mãi không được vượt quá 150 ký tự.");

        RuleFor(x => x.DiscountType)
            .Must(PromotionDiscountType.IsValid)
            .WithMessage("Loại giảm giá chỉ hỗ trợ PERCENT hoặc FIXED.");

        RuleFor(x => x.DiscountValue)
            .GreaterThan(0m).WithMessage("Mức giảm giá phải lớn hơn 0.");

        RuleFor(x => x.DiscountValue)
            .LessThanOrEqualTo(100m)
            .When(x => PromotionDiscountType.Normalize(x.DiscountType) == PromotionDiscountType.Percent)
            .WithMessage("Mức giảm theo phần trăm không được vượt quá 100%.");
    }
}
