using FluentValidation;

namespace GymX.Application.Modules.Schedules.Commands.ReplaceWorkScheduleEmployee;

public class ReplaceWorkScheduleEmployeeCommandValidator : AbstractValidator<ReplaceWorkScheduleEmployeeCommand>
{
    public ReplaceWorkScheduleEmployeeCommandValidator()
    {
        RuleFor(x => x.ScheduleId)
            .NotEmpty().WithMessage("ID ca làm việc không được để trống.");

        RuleFor(x => x.NewEmployeeId)
            .NotEmpty().WithMessage("Vui lòng chọn nhân viên thay thế.");

        When(x => !string.IsNullOrWhiteSpace(x.Note), () =>
        {
            RuleFor(x => x.Note!)
                .MaximumLength(500).WithMessage("Ghi chú tối đa 500 ký tự.");
        });
    }
}
