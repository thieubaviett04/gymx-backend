using FluentValidation;

namespace GymX.Application.Modules.Employees.Commands.AttendanceCheck;

public sealed class ManualCheckAttendanceCommandValidator : AbstractValidator<ManualCheckAttendanceCommand>
{
    public ManualCheckAttendanceCommandValidator()
    {
        RuleFor(x => x.EmployeeId)
            .NotEmpty().WithMessage("Mã nhân viên không được để trống.");

        RuleFor(x => x.Note)
            .MaximumLength(500).WithMessage("Ghi chú chấm công tối đa 500 ký tự.");
    }
}
