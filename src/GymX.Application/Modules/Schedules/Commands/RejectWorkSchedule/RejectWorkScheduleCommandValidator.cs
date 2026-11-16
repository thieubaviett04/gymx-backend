using FluentValidation;

namespace GymX.Application.Modules.Schedules.Commands.RejectWorkSchedule;

public class RejectWorkScheduleCommandValidator : AbstractValidator<RejectWorkScheduleCommand>
{
    public RejectWorkScheduleCommandValidator()
    {
        RuleFor(x => x.ScheduleId)
            .NotEmpty().WithMessage("ID ca làm việc không được để trống.");

        RuleFor(x => x.Reason)
            .NotEmpty().WithMessage("Lý do từ chối không được để trống.")
            .MaximumLength(500).WithMessage("Lý do từ chối tối đa 500 ký tự.");
    }
}
