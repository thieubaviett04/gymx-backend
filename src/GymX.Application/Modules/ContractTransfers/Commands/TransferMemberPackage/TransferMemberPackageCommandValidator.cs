using FluentValidation;

namespace GymX.Application.Modules.ContractTransfers.Commands.TransferMemberPackage;

public sealed class TransferMemberPackageCommandValidator : AbstractValidator<TransferMemberPackageCommand>
{
    public TransferMemberPackageCommandValidator()
    {
        RuleFor(x => x.SourceMemberId)
            .NotEmpty().WithMessage("ID hội viên chuyển nhượng không được để trống.");

        RuleFor(x => x.PackageId)
            .NotEmpty().WithMessage("ID gói tập không được để trống.");

        RuleFor(x => x.TargetMemberId)
            .NotEmpty().WithMessage("ID hội viên nhận không được để trống.")
            .NotEqual(x => x.SourceMemberId).WithMessage("Không thể chuyển nhượng gói tập cho chính hội viên này.");

        When(x => x.TransferFee.HasValue, () =>
        {
            RuleFor(x => x.TransferFee!.Value)
                .GreaterThanOrEqualTo(0).WithMessage("Phí chuyển nhượng không được âm.");
        });
    }
}
