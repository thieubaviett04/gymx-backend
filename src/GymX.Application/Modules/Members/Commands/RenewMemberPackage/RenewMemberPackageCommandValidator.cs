using FluentValidation;

namespace GymX.Application.Modules.Members.Commands.RenewMemberPackage;

public class RenewMemberPackageCommandValidator : AbstractValidator<RenewMemberPackageCommand>
{
    public RenewMemberPackageCommandValidator()
    {
        RuleFor(x => x.MemberId)
            .NotEmpty().WithMessage("ID hội viên không được để trống.");

        RuleFor(x => x.Price)
            .GreaterThanOrEqualTo(0).WithMessage("Số tiền gia hạn không được âm.");

        When(x => x.ExtensionDays.HasValue, () =>
        {
            RuleFor(x => x.ExtensionDays!.Value)
                .GreaterThan(0).WithMessage("Số ngày gia hạn phải lớn hơn 0.");
        });

        When(x => x.AdditionalSessions.HasValue, () =>
        {
            RuleFor(x => x.AdditionalSessions!.Value)
                .GreaterThan(0).WithMessage("Số buổi gia hạn phải lớn hơn 0.");
        });
    }
}
