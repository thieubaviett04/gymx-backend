using FluentValidation;

namespace GymX.Application.Modules.Schedules.Commands.AssignWorkSchedule;

public class AssignWorkScheduleCommandValidator : AbstractValidator<AssignWorkScheduleCommand>
{
    public AssignWorkScheduleCommandValidator()
    {
        RuleFor(x => x.EmployeeId)
            .NotEmpty().WithMessage("ID nhân viên không được để trống.");

        RuleFor(x => x.ShiftId)
            .NotEmpty().WithMessage("ID ca làm việc không được để trống.");

        RuleFor(x => x.WorkDate)
            .NotEmpty().WithMessage("Ngày làm việc không được để trống.");

        When(x => !string.IsNullOrWhiteSpace(x.Note), () =>
        {
            RuleFor(x => x.Note!)
                .MaximumLength(500).WithMessage("Ghi chú tối đa 500 ký tự.");
        });
    }
}
