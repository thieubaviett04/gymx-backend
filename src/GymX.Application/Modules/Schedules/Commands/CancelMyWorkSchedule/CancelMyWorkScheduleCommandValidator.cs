using FluentValidation;

namespace GymX.Application.Modules.Schedules.Commands.CancelMyWorkSchedule;

public class CancelMyWorkScheduleCommandValidator : AbstractValidator<CancelMyWorkScheduleCommand>
{
    public CancelMyWorkScheduleCommandValidator()
    {
        RuleFor(x => x.ScheduleId)
            .NotEmpty().WithMessage("Mã ca làm việc không hợp lệ.");
    }
}
