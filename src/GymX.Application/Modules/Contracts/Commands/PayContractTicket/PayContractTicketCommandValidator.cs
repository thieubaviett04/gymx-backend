using FluentValidation;
using GymX.Domain.Constants;
using GymX.Domain.Constants.Contracts;

namespace GymX.Application.Modules.Contracts.Commands.PayContractTicket;

public sealed class PayContractTicketCommandValidator : AbstractValidator<PayContractTicketCommand>
{
    public PayContractTicketCommandValidator()
    {
        RuleFor(x => x.TicketId)
            .NotEmpty().WithMessage("Mã phiếu nghiệp vụ không được để trống.");

        RuleFor(x => x.TicketType)
            .NotEmpty().WithMessage("Loại phiếu nghiệp vụ không được để trống.")
            .Must(type =>
            {
                var normalized = type.Trim().ToUpperInvariant();
                return normalized is ContractTicketTypes.Renewal or ContractTicketTypes.Freeze or ContractTicketTypes.Transfer or ContractTicketTypes.Cancellation;
            }).WithMessage("Loại phiếu nghiệp vụ không hợp lệ.");

        RuleFor(x => x.PaymentMethod)
            .Must(method => string.IsNullOrWhiteSpace(method) || PaymentMethodType.IsSupportedPaymentMethod(method))
            .WithMessage("Phương thức thanh toán chỉ hỗ trợ CASH hoặc VIETQR.");
    }
}
