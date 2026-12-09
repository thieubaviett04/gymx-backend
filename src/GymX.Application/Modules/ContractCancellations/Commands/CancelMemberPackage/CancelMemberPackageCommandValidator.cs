using FluentValidation;

namespace GymX.Application.Modules.ContractCancellations.Commands.CancelMemberPackage;

public sealed class CancelMemberPackageCommandValidator : AbstractValidator<CancelMemberPackageCommand>
{
    public CancelMemberPackageCommandValidator()
    {
        RuleFor(x => x.MemberId)
            .NotEmpty().WithMessage("ID hội viên không được để trống.");

        RuleFor(x => x.PackageId)
            .NotEmpty().WithMessage("ID hợp đồng không được để trống.");

        RuleFor(x => x.Reason)
            .MaximumLength(500).WithMessage("Lý do hủy hợp đồng tối đa 500 ký tự.");
    }
}
