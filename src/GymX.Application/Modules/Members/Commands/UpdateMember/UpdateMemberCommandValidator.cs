using FluentValidation;

namespace GymX.Application.Modules.Members.Commands.UpdateMember;

public class UpdateMemberCommandValidator : AbstractValidator<UpdateMemberCommand>
{
    public UpdateMemberCommandValidator()
    {
        RuleFor(x => x.MemberId)
            .NotEmpty().WithMessage("ID hội viên không được để trống.");

        When(x => !string.IsNullOrWhiteSpace(x.FullName), () =>
        {
            RuleFor(x => x.FullName!)
                .MaximumLength(150).WithMessage("Họ và tên tối đa 150 ký tự.");
        });

        When(x => !string.IsNullOrWhiteSpace(x.PhoneNumber), () =>
        {
            RuleFor(x => x.PhoneNumber!)
                .Matches(@"^0\d{9}$").WithMessage("Số điện thoại phải có 10 chữ số và bắt đầu bằng số 0.");
        });

        When(x => !string.IsNullOrWhiteSpace(x.EmergencyContactPhone), () =>
        {
            RuleFor(x => x.EmergencyContactPhone!)
                .Matches(@"^0\d{9}$").WithMessage("Số điện thoại liên hệ khẩn cấp phải có 10 chữ số và bắt đầu bằng số 0.");
        });
    }
}
