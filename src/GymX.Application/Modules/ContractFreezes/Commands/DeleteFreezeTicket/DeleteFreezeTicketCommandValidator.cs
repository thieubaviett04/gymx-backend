using FluentValidation;

namespace GymX.Application.Modules.ContractFreezes.Commands.DeleteFreezeTicket;

public sealed class DeleteFreezeTicketCommandValidator : AbstractValidator<DeleteFreezeTicketCommand>
{
    public DeleteFreezeTicketCommandValidator()
    {
        RuleFor(x => x.TicketId)
            .NotEmpty().WithMessage("Mã phiếu bảo lưu không được để trống.");
    }
}
