using FluentValidation;
using GymX.Application.Modules.Payments.DTOs;

namespace GymX.Application.Modules.ContractRenewals.Commands.RenewMemberPackage;

public sealed class RenewMemberPackageCommandValidator : AbstractValidator<RenewMemberPackageCommand>
{
    public RenewMemberPackageCommandValidator()
    {
        RuleFor(x => x.MemberId)
            .NotEmpty().WithMessage("ID hội viên không được để trống.");

        RuleFor(x => x.Price)
            .GreaterThanOrEqualTo(0).WithMessage("Số tiền gia hạn không được âm.");

        When(x => x.ExtensionDays.HasValue, () =>
        {
            RuleFor(x => x.ExtensionDays!.Value)
                .GreaterThan(0).WithMessage("Số ngày gia hạn phải lớn hơn 0.");
        });

        When(x => x.AdditionalSessions.HasValue, () =>
        {
            RuleFor(x => x.AdditionalSessions!.Value)
                .GreaterThan(0).WithMessage("Số buổi gia hạn phải lớn hơn 0.");
        });

        RuleFor(command => command.PaymentMethod)
            .Must(method => string.IsNullOrWhiteSpace(method) || PaymentGatewayHelper.IsSupportedPaymentMethod(method))
            .WithMessage("Phương thức thanh toán chỉ hỗ trợ CASH hoặc VIETQR.");
    }
}
