using FluentValidation;

namespace GymX.Application.Modules.ContractCancellations.Commands.RevokeCancellationTicket;

public sealed class RevokeCancellationTicketCommandValidator : AbstractValidator<RevokeCancellationTicketCommand>
{
    public RevokeCancellationTicketCommandValidator()
    {
        RuleFor(x => x.TicketId)
            .NotEmpty().WithMessage("Mã phiếu hủy không được để trống.");

        RuleFor(x => x.Reason)
            .MaximumLength(500).WithMessage("Lý do thu hồi tối đa 500 ký tự.");
    }
}
