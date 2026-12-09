using FluentValidation;

namespace GymX.Application.Modules.POS.Commands.MarkDayTicketUsed;

public sealed class MarkDayTicketUsedCommandValidator : AbstractValidator<MarkDayTicketUsedCommand>
{
    public MarkDayTicketUsedCommandValidator()
    {
        RuleFor(x => x.Id)
            .NotEmpty().WithMessage("Mã vé ngày không được để trống.");
    }
}
