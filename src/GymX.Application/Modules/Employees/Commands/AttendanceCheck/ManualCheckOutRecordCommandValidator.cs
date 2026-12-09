using FluentValidation;

namespace GymX.Application.Modules.Employees.Commands.AttendanceCheck;

public sealed class ManualCheckOutRecordCommandValidator : AbstractValidator<ManualCheckOutRecordCommand>
{
    public ManualCheckOutRecordCommandValidator()
    {
        RuleFor(x => x.AttendanceId)
            .NotEmpty().WithMessage("Mã phiên chấm công không được để trống.");

        RuleFor(x => x.Note)
            .MaximumLength(500).WithMessage("Ghi chú chấm công tối đa 500 ký tự.");
    }
}
