using FluentValidation;

namespace GymX.Application.Modules.Contracts.Commands.ActivateMemberPackage;

public sealed class ActivateMemberPackageCommandValidator : AbstractValidator<ActivateMemberPackageCommand>
{
    public ActivateMemberPackageCommandValidator()
    {
        RuleFor(x => x.MemberId)
            .NotEmpty().WithMessage("ID hội viên không được để trống.");

        RuleFor(x => x.PackageId)
            .NotEmpty().WithMessage("ID hợp đồng không được để trống.");
    }
}
