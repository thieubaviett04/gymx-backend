using FluentValidation;

namespace GymX.Application.Modules.Members.Commands.CreateMember;

public class CreateMemberCommandValidator : AbstractValidator<CreateMemberCommand>
{
    public CreateMemberCommandValidator()
    {
        RuleFor(x => x.FullName)
            .NotEmpty().WithMessage("Họ và tên không được để trống.")
            .MaximumLength(150).WithMessage("Họ và tên tối đa 150 ký tự.");

        When(x => !string.IsNullOrWhiteSpace(x.Email), () =>
        {
            RuleFor(x => x.Email!)
                .EmailAddress().WithMessage("Email không đúng định dạng.")
                .MaximumLength(255).WithMessage("Email tối đa 255 ký tự.");
        });

        RuleFor(x => x.PhoneNumber)
            .NotEmpty().WithMessage("Số điện thoại không được để trống.")
            .Matches(@"^0\d{9}$").WithMessage("Số điện thoại phải có 10 chữ số và bắt đầu bằng số 0.");

        When(x => !string.IsNullOrWhiteSpace(x.EmergencyContactPhone), () =>
        {
            RuleFor(x => x.EmergencyContactPhone!)
                .Matches(@"^0\d{9}$")
                .WithMessage("Số điện thoại liên hệ khẩn cấp phải có 10 chữ số và bắt đầu bằng số 0.");
        });
    }
}
