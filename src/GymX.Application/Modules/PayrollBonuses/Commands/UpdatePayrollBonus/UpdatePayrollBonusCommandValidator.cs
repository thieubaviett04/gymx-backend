using FluentValidation;
using GymX.Domain.Constants.Payroll;

namespace GymX.Application.Modules.PayrollBonuses.Commands.UpdatePayrollBonus;

public sealed class UpdatePayrollBonusCommandValidator : AbstractValidator<UpdatePayrollBonusCommand>
{
    public UpdatePayrollBonusCommandValidator()
    {
        RuleFor(x => x.BonusType)
            .NotEmpty()
            .WithMessage("Vui lòng chọn hình thức thưởng.")
            .Must(PayrollBonusTypes.IsValid)
            .WithMessage("Hình thức thưởng chỉ hỗ trợ Thưởng KPI hoặc Thưởng lễ tết.");

        RuleFor(x => x.Amount)
            .GreaterThanOrEqualTo(0)
            .WithMessage("Số tiền khen thưởng không được nhỏ hơn 0.");
    }
}

