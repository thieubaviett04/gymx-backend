using FluentValidation;

namespace GymX.Application.Modules.POS.Commands.CancelDayTicket;

public sealed class CancelDayTicketCommandValidator : AbstractValidator<CancelDayTicketCommand>
{
    public CancelDayTicketCommandValidator()
    {
        RuleFor(x => x.Id)
            .NotEmpty().WithMessage("Mã vé ngày không được để trống.");

        RuleFor(x => x.Reason)
            .MaximumLength(500).WithMessage("Lý do hủy vé tối đa 500 ký tự.");
    }
}
