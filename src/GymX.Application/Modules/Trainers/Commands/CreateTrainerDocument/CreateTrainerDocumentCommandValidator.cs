using FluentValidation;
using GymX.Domain.Constants;

namespace GymX.Application.Modules.Trainers.Commands.CreateTrainerDocument;

public class CreateTrainerDocumentCommandValidator : AbstractValidator<CreateTrainerDocumentCommand>
{
    public CreateTrainerDocumentCommandValidator()
    {
        RuleFor(command => command.DocumentType)
            .NotEmpty().WithMessage("Vui lòng chọn loại chứng chỉ.")
            .Must(docType => TrainerDocumentTypes.All.Contains(docType.Trim().ToUpperInvariant()))
            .WithMessage("Loại chứng chỉ không hợp lệ.");

        RuleFor(command => command.DocumentName)
            .NotEmpty().WithMessage("Vui lòng nhập tên chứng chỉ.")
            .MaximumLength(150).WithMessage("Tên chứng chỉ không được vượt quá 150 ký tự.");

        RuleFor(command => command.IssuingOrganization)
            .NotEmpty().WithMessage("Vui lòng nhập tổ chức cấp.")
            .MaximumLength(150).WithMessage("Tổ chức cấp không được vượt quá 150 ký tự.");

        RuleFor(command => command.DocumentNumber)
            .MaximumLength(100).WithMessage("Số chứng chỉ không được vượt quá 100 ký tự.")
            .When(command => !string.IsNullOrWhiteSpace(command.DocumentNumber));

        RuleFor(command => command.FileUrl)
            .NotEmpty().WithMessage("Vui lòng tải lên tệp chứng chỉ.")
            .MaximumLength(500).WithMessage("Đường dẫn tệp chứng chỉ quá dài.");
    }
}
