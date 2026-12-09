using FluentValidation;
using GymX.Domain.Constants;

namespace GymX.Application.Modules.Members.Commands.ChangeMemberStatus;

public sealed class ChangeMemberStatusCommandValidator : AbstractValidator<ChangeMemberStatusCommand>
{
    public ChangeMemberStatusCommandValidator()
    {
        RuleFor(x => x.MemberId)
            .NotEmpty().WithMessage("Mã hội viên không được để trống.");

        RuleFor(x => x.Status)
            .NotEmpty().WithMessage("Trạng thái hội viên không được để trống.")
            .Must(status =>
            {
                var upper = status.Trim().ToUpperInvariant();
                return upper is MemberStatus.Active or MemberStatus.Inactive or MemberStatus.Suspended;
            }).WithMessage("Trạng thái hội viên không hợp lệ.");
    }
}
