using FluentValidation;
using GymX.Domain.Constants;

namespace GymX.Application.Modules.Contracts.Commands.RegisterMemberPackage;

public sealed class RegisterMemberPackageCommandValidator : AbstractValidator<RegisterMemberPackageCommand>
{
    public RegisterMemberPackageCommandValidator()
    {
        RuleFor(x => x.MemberId)
            .NotEmpty().WithMessage("ID hội viên không được để trống.");

        RuleFor(x => x.PackageId)
            .NotEmpty().WithMessage("ID gói tập không được để trống.");

        RuleFor(x => x.StartDate)
            .Must(startDate =>
            {
                var utcToday = DateOnly.FromDateTime(DateTime.UtcNow);
                var vnToday = DateOnly.FromDateTime(DateTime.UtcNow.AddHours(7));
                var minToday = utcToday < vnToday ? utcToday : vnToday;
                return startDate >= minToday;
            })
            .WithMessage("Ngày bắt đầu phải từ ngày hiện tại trở đi.");

        RuleFor(x => x.Price)
            .GreaterThanOrEqualTo(0)
            .When(x => x.Price.HasValue)
            .WithMessage("Giá gói tập không được âm.");

        RuleFor(command => command.PaymentMethod)
            .Must(method => string.IsNullOrWhiteSpace(method) || PaymentMethodType.IsSupportedPaymentMethod(method))
            .WithMessage("Phương thức thanh toán chỉ hỗ trợ CASH hoặc VIETQR.");

        RuleFor(x => x.Note)
            .MaximumLength(500)
            .When(x => !string.IsNullOrEmpty(x.Note))
            .WithMessage("Ghi chú không được vượt quá 500 ký tự.");
    }
}
