using FluentValidation;

namespace GymX.Application.Modules.POS.Commands.DeleteDayTicket;

public sealed class DeleteDayTicketCommandValidator : AbstractValidator<DeleteDayTicketCommand>
{
    public DeleteDayTicketCommandValidator()
    {
        RuleFor(x => x.Id)
            .NotEmpty().WithMessage("Mã vé ngày không được để trống.");
    }
}
