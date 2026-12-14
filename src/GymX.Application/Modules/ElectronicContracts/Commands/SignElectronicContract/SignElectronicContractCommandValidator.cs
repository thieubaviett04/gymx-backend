using FluentValidation;
using GymX.Domain.Constants.Contracts;

namespace GymX.Application.Modules.ElectronicContracts.Commands.SignElectronicContract;

public sealed class SignElectronicContractCommandValidator : AbstractValidator<SignElectronicContractCommand>
{
    public SignElectronicContractCommandValidator()
    {
        RuleFor(command => command.SigningToken)
            .NotEmpty()
            .WithMessage("Mã liên kết ký hợp đồng không được để trống.");

        RuleFor(command => command.OtpCode)
            .NotEmpty()
            .Length(ElectronicContractDefaults.OtpLength)
            .WithMessage("Mã OTP xác thực phải gồm đúng 6 chữ số.");

        RuleFor(command => command.SignatureImageBase64)
            .NotEmpty()
            .WithMessage("Vui lòng vẽ chữ ký tay trước khi xác nhận ký.");

        RuleFor(command => command.AcceptedTerms)
            .Equal(true)
            .WithMessage("Vui lòng xác nhận đồng ý với toàn bộ điều khoản hợp đồng.");
    }
}
