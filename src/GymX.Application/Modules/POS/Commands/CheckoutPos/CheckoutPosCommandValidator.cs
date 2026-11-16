using FluentValidation;

namespace GymX.Application.Modules.POS.Commands.CheckoutPos;

public sealed class CheckoutPosCommandValidator : AbstractValidator<CheckoutPosCommand>
{
    public CheckoutPosCommandValidator()
    {
        RuleFor(x => x.Items)
            .NotEmpty().WithMessage("Danh sách sản phẩm không được để trống.");

        RuleForEach(x => x.Items).ChildRules(item =>
        {
            item.RuleFor(i => i.ItemCode)
                .NotEmpty().WithMessage("Mã sản phẩm không được để trống.");

            item.RuleFor(i => i.ItemName)
                .NotEmpty().WithMessage("Tên sản phẩm không được để trống.");

            item.RuleFor(i => i.Quantity)
                .GreaterThan(0).WithMessage("Số lượng sản phẩm phải lớn hơn 0.");

            item.RuleFor(i => i.UnitPrice)
                .GreaterThanOrEqualTo(0).WithMessage("Đơn giá không hợp lệ.");
        });

        RuleFor(x => x.PaymentMethod)
            .NotEmpty().WithMessage("Phương thức thanh toán không được để trống.")
            .Must(m => m == "CASH" || m == "BANK_TRANSFER" || m == "ONLINE_GATEWAY")
            .WithMessage("Phương thức thanh toán không hợp lệ.");

        RuleFor(x => x.CustomerType)
            .NotEmpty().WithMessage("Loại khách hàng không được để trống.")
            .Must(c => c == "GUEST" || c == "MEMBER")
            .WithMessage("Loại khách hàng không hợp lệ.");
    }
}
