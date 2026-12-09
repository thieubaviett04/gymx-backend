using FluentValidation;
using GymX.Domain.Constants;

namespace GymX.Application.Modules.Employees.Commands.ChangeEmployeeStatus;

public sealed class ChangeEmployeeStatusCommandValidator : AbstractValidator<ChangeEmployeeStatusCommand>
{
    public ChangeEmployeeStatusCommandValidator()
    {
        RuleFor(x => x.EmployeeId)
            .NotEmpty().WithMessage("Mã nhân viên không được để trống.");

        RuleFor(x => x.Status)
            .NotEmpty().WithMessage("Trạng thái nhân viên không được để trống.")
            .Must(status =>
            {
                var upper = status.Trim().ToUpperInvariant();
                return upper is EmployeeStatus.Active or EmployeeStatus.OnLeave or EmployeeStatus.Inactive;
            }).WithMessage("Trạng thái nhân viên không hợp lệ.");
    }
}
