using FluentValidation;
using GymX.Domain.Constants;

namespace GymX.Application.Modules.MemberViolations.Commands.ReviewMemberViolation;

public class ReviewMemberViolationCommandValidator : AbstractValidator<ReviewMemberViolationCommand>
{
    public ReviewMemberViolationCommandValidator()
    {
        RuleFor(x => x.Id)
            .NotEmpty().WithMessage("Mã biên bản vi phạm không hợp lệ.");

        When(x => x.Approve, () =>
        {
            RuleFor(x => x.AppliedPolicy)
                .NotEmpty().WithMessage("Vui lòng chọn chính sách xử lý khi duyệt biên bản.")
                .Must(MemberViolationPolicy.IsValid)
                .WithMessage("Chính sách xử lý không hợp lệ (WARNING, FINE, SUSPEND, BAN).");

            RuleFor(x => x.SuspensionDays)
                .NotNull().WithMessage("Vui lòng nhập số ngày tạm ngưng sử dụng dịch vụ.")
                .GreaterThan(0).WithMessage("Số ngày tạm ngưng dịch vụ phải lớn hơn 0.")
                .LessThanOrEqualTo(365).WithMessage("Số ngày tạm ngưng tối đa là 365 ngày.")
                .When(x => string.Equals(x.AppliedPolicy, MemberViolationPolicy.Suspend, StringComparison.OrdinalIgnoreCase));
        });

        RuleFor(x => x.ReviewNote)
            .MaximumLength(1000).WithMessage("Ghi chú duyệt không được vượt quá 1000 ký tự.");
    }
}
