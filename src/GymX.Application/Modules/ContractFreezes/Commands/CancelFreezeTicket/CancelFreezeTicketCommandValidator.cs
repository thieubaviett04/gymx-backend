using FluentValidation;

namespace GymX.Application.Modules.ContractFreezes.Commands.CancelFreezeTicket;

public sealed class CancelFreezeTicketCommandValidator : AbstractValidator<CancelFreezeTicketCommand>
{
    public CancelFreezeTicketCommandValidator()
    {
        RuleFor(x => x.TicketId)
            .NotEmpty().WithMessage("Mã phiếu bảo lưu không được để trống.");

        RuleFor(x => x.Reason)
            .MaximumLength(500).WithMessage("Lý do hủy tối đa 500 ký tự.");
    }
}
