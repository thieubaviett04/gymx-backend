using FluentValidation;
using GymX.Application.Modules.Payments.DTOs;

namespace GymX.Application.Modules.POS.Commands.CheckoutPos;

public sealed class CheckoutPosCommandValidator : AbstractValidator<CheckoutPosCommand>
{
    public CheckoutPosCommandValidator()
    {
        RuleFor(command => command.PaymentMethod)
            .NotEmpty().WithMessage("Phương thức thanh toán không được để trống.")
            .Must(PaymentGatewayHelper.IsSupportedPaymentMethod)
            .WithMessage("Phương thức thanh toán không hợp lệ.");

        RuleFor(command => command.CustomerType)
            .NotEmpty().WithMessage("Loại khách hàng không được để trống.")
            .Must(customerType =>
                string.Equals(customerType, "GUEST", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(customerType, "MEMBER", StringComparison.OrdinalIgnoreCase))
            .WithMessage("Loại khách hàng không hợp lệ.");

        RuleFor(command => command.MemberId)
            .NotEmpty().When(command => string.Equals(command.CustomerType, "MEMBER", StringComparison.OrdinalIgnoreCase))
            .WithMessage("Vui lòng chọn hội viên khi bán vé cho hội viên.");

        RuleFor(command => command.Quantity)
            .InclusiveBetween(1, 100)
            .When(command => command.Items == null || command.Items.Count == 0)
            .WithMessage("Số lượng vé phải từ 1 đến 100.");

        RuleFor(command => command.VatPercent)
            .InclusiveBetween(0m, 100m)
            .WithMessage("Thuế suất VAT không hợp lệ.");

        RuleFor(command => command.GuestPhone)
            .Matches(@"^[0-9+\-\s]{8,20}$")
            .When(command => !string.IsNullOrWhiteSpace(command.GuestPhone))
            .WithMessage("Số điện thoại khách không hợp lệ.");
    }
}
