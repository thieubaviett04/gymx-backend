using FluentValidation;

namespace GymX.Application.Modules.Members.Commands.SuspendMemberPackage;

public class SuspendMemberPackageCommandValidator : AbstractValidator<SuspendMemberPackageCommand>
{
    public SuspendMemberPackageCommandValidator()
    {
        RuleFor(x => x.MemberId)
            .NotEmpty().WithMessage("ID hội viên không được để trống.");

        RuleFor(x => x.PackageId)
            .NotEmpty().WithMessage("ID gói tập không được để trống.");

        RuleFor(x => x.FreezeDays)
            .GreaterThan(0).WithMessage("Số ngày bảo lưu phải lớn hơn 0.")
            .LessThanOrEqualTo(365).WithMessage("Số ngày bảo lưu tối đa là 365 ngày.");

        RuleFor(x => x.Reason)
            .NotEmpty().WithMessage("Lý do bảo lưu không được để trống.")
            .MaximumLength(500).WithMessage("Lý do bảo lưu tối đa 500 ký tự.");
    }
}
