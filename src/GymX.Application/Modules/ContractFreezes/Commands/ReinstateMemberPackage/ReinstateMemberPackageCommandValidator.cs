using FluentValidation;

namespace GymX.Application.Modules.ContractFreezes.Commands.ReinstateMemberPackage;

public sealed class ReinstateMemberPackageCommandValidator : AbstractValidator<ReinstateMemberPackageCommand>
{
    public ReinstateMemberPackageCommandValidator()
    {
        RuleFor(x => x.MemberId)
            .NotEmpty().WithMessage("ID hội viên không được để trống.");

        RuleFor(x => x.PackageId)
            .NotEmpty().WithMessage("ID hợp đồng không được để trống.");
    }
}
