using FluentValidation;

namespace GymX.Application.Modules.ConsultationRequests.Commands.UpdateConsultationStatus;

public class UpdateConsultationStatusCommandValidator : AbstractValidator<UpdateConsultationStatusCommand>
{
    public UpdateConsultationStatusCommandValidator()
    {
        RuleFor(command => command.Id).NotEmpty();
        RuleFor(command => command.Status).NotEmpty().WithMessage("Vui lòng chọn trạng thái xử lý.");
        RuleFor(command => command.StaffNote)
            .MaximumLength(1000).WithMessage("Ghi chú xử lý không được vượt quá 1000 ký tự.")
            .When(command => !string.IsNullOrWhiteSpace(command.StaffNote));
    }
}
