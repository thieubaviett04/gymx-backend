using FluentValidation;

namespace GymX.Application.Modules.Contracts.Commands.UpdateMemberPackage;

public sealed class UpdateMemberPackageCommandValidator : AbstractValidator<UpdateMemberPackageCommand>
{
    public UpdateMemberPackageCommandValidator()
    {
        RuleFor(x => x.MemberId)
            .NotEmpty().WithMessage("ID hội viên không được để trống.");

        RuleFor(x => x.PackageId)
            .NotEmpty().WithMessage("ID hợp đồng không được để trống.");

        RuleFor(x => x.DiscountPercent)
            .InclusiveBetween(0m, 100m)
            .When(x => x.DiscountPercent.HasValue)
            .WithMessage("Phần trăm giảm giá phải từ 0% đến 100%.");

        RuleFor(x => x.DiscountAmount)
            .GreaterThanOrEqualTo(0m)
            .When(x => x.DiscountAmount.HasValue)
            .WithMessage("Số tiền giảm giá không được âm.");
    }
}
