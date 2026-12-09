using FluentValidation;

namespace GymX.Application.Modules.MemberViolations.Commands.CreateMemberViolation;

public class CreateMemberViolationCommandValidator : AbstractValidator<CreateMemberViolationCommand>
{
    public CreateMemberViolationCommandValidator()
    {
        RuleFor(x => x.MemberId)
            .NotEmpty().WithMessage("Vui lòng chọn hội viên vi phạm.");

        RuleFor(x => x.PenaltyRuleId)
            .NotEmpty().WithMessage("Vui lòng chọn quy định vi phạm.");

        RuleFor(x => x.OccurredAt)
            .NotEmpty().WithMessage("Vui lòng chọn thời điểm vi phạm.")
            .LessThanOrEqualTo(_ => DateTime.UtcNow.AddMinutes(5))
            .WithMessage("Thời điểm vi phạm không được lớn hơn hiện tại.");

        RuleFor(x => x.EvidenceUrl)
            .MaximumLength(1000).WithMessage("Đường dẫn bằng chứng không được vượt quá 1000 ký tự.");

        RuleFor(x => x.Note)
            .MaximumLength(1000).WithMessage("Ghi chú không được vượt quá 1000 ký tự.");
    }
}
