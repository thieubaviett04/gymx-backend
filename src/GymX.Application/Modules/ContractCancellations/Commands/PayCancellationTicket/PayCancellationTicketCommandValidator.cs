using FluentValidation;
using GymX.Domain.Constants;

namespace GymX.Application.Modules.ContractCancellations.Commands.PayCancellationTicket;

public sealed class PayCancellationTicketCommandValidator : AbstractValidator<PayCancellationTicketCommand>
{
    public PayCancellationTicketCommandValidator()
    {
        RuleFor(x => x.TicketId)
            .NotEmpty().WithMessage("Mã phiếu hủy không được để trống.");

        RuleFor(x => x.PaymentMethod)
            .Must(method => string.IsNullOrWhiteSpace(method) || PaymentMethodType.IsSupportedPaymentMethod(method))
            .WithMessage("Phương thức thanh toán chỉ hỗ trợ CASH hoặc VIETQR.");
    }
}
