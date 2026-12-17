using FluentValidation;

namespace GymX.Application.Modules.ElectronicContracts.Commands.SendSigningLink;

public sealed class SendSigningLinkCommandValidator : AbstractValidator<SendSigningLinkCommand>
{
    public SendSigningLinkCommandValidator()
    {
        RuleFor(command => command.ReferenceId)
            .NotEmpty()
            .WithMessage("Mã chứng từ tham chiếu không được để trống.");
    }
}
