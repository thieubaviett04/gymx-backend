using FluentValidation;

namespace GymX.Application.Modules.Schedules.Commands.RegisterMyWorkSchedules;

public class RegisterMyWorkSchedulesCommandValidator : AbstractValidator<RegisterMyWorkSchedulesCommand>
{
    public RegisterMyWorkSchedulesCommandValidator()
    {
        RuleFor(x => x.Items)
            .NotEmpty().WithMessage("Vui lòng chọn ít nhất một ca làm việc để đăng ký.")
            .Must(items => items.Count <= 21).WithMessage("Chỉ được đăng ký tối đa 21 ca trong một lần gửi.");

        RuleForEach(x => x.Items).ChildRules(item =>
        {
            item.RuleFor(i => i.ShiftId)
                .NotEmpty().WithMessage("Ca làm việc không hợp lệ.");

            item.RuleFor(i => i.Note)
                .MaximumLength(500).WithMessage("Ghi chú không được vượt quá 500 ký tự.");
        });
    }
}
