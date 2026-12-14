using FluentValidation;

namespace GymX.Application.Modules.ElectronicContracts.Commands.RequestContractOtp;

public sealed class RequestContractOtpCommandValidator : AbstractValidator<RequestContractOtpCommand>
{
    public RequestContractOtpCommandValidator()
    {
        RuleFor(command => command.SigningToken)
            .NotEmpty()
            .WithMessage("Mã liên kết ký hợp đồng không được để trống.");
    }
}
