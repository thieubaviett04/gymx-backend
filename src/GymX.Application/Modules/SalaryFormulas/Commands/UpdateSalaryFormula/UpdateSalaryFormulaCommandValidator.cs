using FluentValidation;
using GymX.Domain.Constants;
using GymX.Domain.Constants.Identity;

namespace GymX.Application.Modules.SalaryFormulas.Commands.UpdateSalaryFormula;

public sealed class UpdateSalaryFormulaCommandValidator : AbstractValidator<UpdateSalaryFormulaCommand>
{
    private static readonly string[] ValidRoles = [RoleCode.Trainer, RoleCode.Receptionist];
    private static readonly string[] ValidRateTypes = [SalaryBaseRateType.PerShift];

    public UpdateSalaryFormulaCommandValidator()
    {
        RuleFor(x => x.Id)
            .NotEmpty().WithMessage("Mã công thức tính lương không được để trống.");

        RuleFor(x => x.Name)
            .NotEmpty().WithMessage("Tên công thức tính lương không được để trống.")
            .MaximumLength(150).WithMessage("Tên công thức không được vượt quá 150 ký tự.");

        RuleFor(x => x.TargetRole)
            .NotEmpty().WithMessage("Vai trò áp dụng không được để trống.")
            .Must(role => ValidRoles.Contains(role.ToUpperInvariant()))
            .WithMessage("Vai trò áp dụng không hợp lệ. Chỉ chấp nhận TRAINER hoặc RECEPTIONIST.");

        RuleFor(x => x.BaseRateType)
            .Must(type => string.IsNullOrWhiteSpace(type) || ValidRateTypes.Contains(type.Trim().ToUpperInvariant()))
            .WithMessage("Hình thức trả lương chỉ hỗ trợ lương theo ca (PER_SHIFT).");

        RuleFor(x => x.BaseRate)
            .GreaterThanOrEqualTo(0).WithMessage("Mức lương cơ bản mỗi ca phải là số không âm (>= 0).");

        RuleFor(x => x.StandardWorkDays)
            .InclusiveBetween(1, 60).WithMessage("Số ca chuẩn trong tháng phải từ 1 đến 60 ca.");

        RuleFor(x => x.PricePerPtSession)
            .InclusiveBetween(0, 70).WithMessage("Tỷ lệ thù lao dạy PT phải từ 0% đến 70%.");

        RuleFor(x => x.SalesCommissionPercent)
            .InclusiveBetween(0, 20).WithMessage("Tỷ lệ hoa hồng bán gói phải từ 0% đến 20%.");

        RuleFor(x => x.EffectiveDate)
            .NotEmpty().WithMessage("Ngày áp dụng công thức không được để trống.");

        RuleFor(x => x.Description)
            .MaximumLength(500).WithMessage("Mô tả không được vượt quá 500 ký tự.");
    }
}
