using FluentValidation;
using GymX.Application.Modules.Payments.DTOs;

namespace GymX.Application.Modules.POS.Commands.PayDayTicket;

public sealed class PayDayTicketCommandValidator : AbstractValidator<PayDayTicketCommand>
{
    public PayDayTicketCommandValidator()
    {
        RuleFor(x => x.Id)
            .NotEmpty().WithMessage("Mã vé ngày không được để trống.");

        RuleFor(x => x.PaymentMethod)
            .Must(PaymentGatewayHelper.IsSupportedPaymentMethod)
            .WithMessage("Phương thức thanh toán chỉ hỗ trợ CASH hoặc VIETQR.");
    }
}
