using FluentValidation;

namespace GymX.Application.Modules.ContractTransfers.Commands.CancelTransferTicket;

public sealed class CancelTransferTicketCommandValidator : AbstractValidator<CancelTransferTicketCommand>
{
    public CancelTransferTicketCommandValidator()
    {
        RuleFor(x => x.TicketId)
            .NotEmpty().WithMessage("Mã phiếu sang nhượng không được để trống.");

        RuleFor(x => x.Reason)
            .MaximumLength(500).WithMessage("Lý do hủy tối đa 500 ký tự.");
    }
}
