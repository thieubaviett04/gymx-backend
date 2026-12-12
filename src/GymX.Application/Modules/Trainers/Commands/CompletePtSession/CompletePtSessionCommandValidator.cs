using FluentValidation;

namespace GymX.Application.Modules.Trainers.Commands.CompletePtSession;

public class CompletePtSessionCommandValidator : AbstractValidator<CompletePtSessionCommand>
{
    public CompletePtSessionCommandValidator()
    {
        RuleFor(command => command.MemberPackageId)
            .NotEmpty()
            .WithMessage("Mã hợp đồng PT không hợp lệ.");

        RuleFor(command => command.Notes)
            .MaximumLength(500)
            .WithMessage("Ghi chú buổi tập không được vượt quá 500 ký tự.")
            .When(command => !string.IsNullOrWhiteSpace(command.Notes));
    }
}
