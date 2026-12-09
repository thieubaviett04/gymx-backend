using FluentValidation;

namespace GymX.Application.Modules.ContractRenewals.Commands.UpdateRenewalTicket;

public sealed class UpdateRenewalTicketCommandValidator : AbstractValidator<UpdateRenewalTicketCommand>
{
    public UpdateRenewalTicketCommandValidator()
    {
        RuleFor(x => x.TicketId)
            .NotEmpty().WithMessage("Mã phiếu gia hạn không được để trống.");

        RuleFor(x => x.AddedMonths)
            .GreaterThanOrEqualTo(0).WithMessage("Số tháng gia hạn không được âm.");

        RuleFor(x => x.AddedDays)
            .GreaterThanOrEqualTo(0).WithMessage("Số ngày gia hạn không được âm.");

        RuleFor(x => x.AddedSessions)
            .GreaterThanOrEqualTo(0).WithMessage("Số buổi gia hạn không được âm.");
    }
}
