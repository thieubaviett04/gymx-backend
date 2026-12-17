using FluentValidation;
using GymX.Domain.Constants.Contracts;

namespace GymX.Application.Modules.ElectronicContracts.Commands.VerifyElectronicContractPdf;

public sealed class VerifyElectronicContractPdfCommandValidator : AbstractValidator<VerifyElectronicContractPdfCommand>
{
    public VerifyElectronicContractPdfCommandValidator()
    {
        RuleFor(command => command.PdfBytes)
            .NotNull()
            .Must(bytes => bytes is { Length: > 4 and <= ElectronicContractDefaults.MaxVerifyPdfBytes })
            .WithMessage("Tệp PDF kiểm tra phải hợp lệ và không vượt quá 15MB.");
    }
}
