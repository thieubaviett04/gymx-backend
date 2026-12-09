using FluentValidation;

namespace GymX.Application.Modules.ContractRenewals.Commands.CancelRenewalTicket;

public sealed class CancelRenewalTicketCommandValidator : AbstractValidator<CancelRenewalTicketCommand>
{
    public CancelRenewalTicketCommandValidator()
    {
        RuleFor(x => x.TicketId)
            .NotEmpty().WithMessage("Mã phiếu gia hạn không được để trống.");

        RuleFor(x => x.Reason)
            .MaximumLength(500).WithMessage("Lý do hủy tối đa 500 ký tự.");
    }
}
