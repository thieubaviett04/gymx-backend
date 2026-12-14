using FluentValidation;

namespace GymX.Application.Modules.ElectronicContracts.Commands.SendSigningLink;

public sealed class SendSigningLinkCommandValidator : AbstractValidator<SendSigningLinkCommand>
{
    public SendSigningLinkCommandValidator()
    {
        RuleFor(command => command.MemberPackageId)
            .NotEmpty()
            .WithMessage("Mã gói hội viên không được để trống.");
    }
}
