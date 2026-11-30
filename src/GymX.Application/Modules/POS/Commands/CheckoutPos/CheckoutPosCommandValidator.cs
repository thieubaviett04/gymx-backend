using FluentValidation;
using GymX.Application.Modules.Payments.DTOs;

namespace GymX.Application.Modules.POS.Commands.CheckoutPos;

public sealed class CheckoutPosCommandValidator : AbstractValidator<CheckoutPosCommand>
{
    public CheckoutPosCommandValidator()
    {
        RuleFor(command => command.Items)
            .NotEmpty().WithMessage("Danh sách sản phẩm không được để trống.");

        RuleForEach(command => command.Items).ChildRules(item =>
        {
            item.RuleFor(orderItem => orderItem.ItemCode)
                .NotEmpty().WithMessage("Mã sản phẩm không được để trống.");

            item.RuleFor(orderItem => orderItem.ItemName)
                .NotEmpty().WithMessage("Tên sản phẩm không được để trống.");

            item.RuleFor(orderItem => orderItem.Quantity)
                .GreaterThan(0).WithMessage("Số lượng sản phẩm phải lớn hơn 0.");

            item.RuleFor(orderItem => orderItem.UnitPrice)
                .GreaterThanOrEqualTo(0).WithMessage("Đơn giá không hợp lệ.");
        });

        RuleFor(command => command.PaymentMethod)
            .NotEmpty().WithMessage("Phương thức thanh toán không được để trống.")
            .Must(PaymentGatewayHelper.IsSupportedPaymentMethod)
            .WithMessage("Phương thức thanh toán không hợp lệ.");

        RuleFor(command => command.CustomerType)
            .NotEmpty().WithMessage("Loại khách hàng không được để trống.")
            .Must(customerType => customerType == "GUEST" || customerType == "MEMBER")
            .WithMessage("Loại khách hàng không hợp lệ.");
    }
}
