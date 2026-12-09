using FluentValidation;
using GymX.Application.Modules.Payments.DTOs;

namespace GymX.Application.Modules.Contracts.Commands.PayMemberPackage;

public sealed class PayMemberPackageCommandValidator : AbstractValidator<PayMemberPackageCommand>
{
    public PayMemberPackageCommandValidator()
    {
        RuleFor(x => x.MemberId)
            .NotEmpty().WithMessage("ID hội viên không được để trống.");

        RuleFor(x => x.PackageId)
            .NotEmpty().WithMessage("ID hợp đồng không được để trống.");

        RuleFor(x => x.Amount)
            .GreaterThanOrEqualTo(0m).WithMessage("Số tiền thanh toán không được âm.");

        RuleFor(x => x.PaymentMethod)
            .Must(method => string.IsNullOrWhiteSpace(method) || PaymentGatewayHelper.IsSupportedPaymentMethod(method))
            .WithMessage("Phương thức thanh toán chỉ hỗ trợ CASH hoặc VIETQR.");
    }
}
