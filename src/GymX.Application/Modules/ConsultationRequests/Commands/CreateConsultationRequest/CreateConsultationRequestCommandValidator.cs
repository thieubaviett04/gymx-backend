using FluentValidation;

namespace GymX.Application.Modules.ConsultationRequests.Commands.CreateConsultationRequest;

public class CreateConsultationRequestCommandValidator : AbstractValidator<CreateConsultationRequestCommand>
{
    public CreateConsultationRequestCommandValidator()
    {
        RuleFor(command => command.FullName)
            .NotEmpty().WithMessage("Vui lòng nhập họ và tên.")
            .MaximumLength(150).WithMessage("Họ và tên không được vượt quá 150 ký tự.");

        RuleFor(command => command.PhoneNumber)
            .NotEmpty().WithMessage("Vui lòng nhập số điện thoại liên hệ.")
            .MaximumLength(20).WithMessage("Số điện thoại không hợp lệ.");

        RuleFor(command => command.Email)
            .EmailAddress().WithMessage("Địa chỉ email không hợp lệ.")
            .MaximumLength(150).WithMessage("Email không được vượt quá 150 ký tự.")
            .When(command => !string.IsNullOrWhiteSpace(command.Email));

        RuleFor(command => command.Note)
            .MaximumLength(1000).WithMessage("Ghi chú không được vượt quá 1000 ký tự.")
            .When(command => !string.IsNullOrWhiteSpace(command.Note));
    }
}
