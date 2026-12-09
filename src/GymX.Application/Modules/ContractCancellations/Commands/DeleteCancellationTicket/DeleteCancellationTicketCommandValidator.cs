using FluentValidation;

namespace GymX.Application.Modules.ContractCancellations.Commands.DeleteCancellationTicket;

public sealed class DeleteCancellationTicketCommandValidator : AbstractValidator<DeleteCancellationTicketCommand>
{
    public DeleteCancellationTicketCommandValidator()
    {
        RuleFor(x => x.TicketId)
            .NotEmpty().WithMessage("Mã phiếu hủy không được để trống.");
    }
}
