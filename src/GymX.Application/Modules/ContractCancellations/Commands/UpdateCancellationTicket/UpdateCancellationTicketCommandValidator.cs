using FluentValidation;

namespace GymX.Application.Modules.ContractCancellations.Commands.UpdateCancellationTicket;

public sealed class UpdateCancellationTicketCommandValidator : AbstractValidator<UpdateCancellationTicketCommand>
{
    public UpdateCancellationTicketCommandValidator()
    {
        RuleFor(x => x.TicketId)
            .NotEmpty().WithMessage("Mã phiếu hủy không được để trống.");

        RuleFor(x => x.CancelFee)
            .GreaterThanOrEqualTo(0m).WithMessage("Phí hủy không được âm.");

        RuleFor(x => x.RefundAmount)
            .GreaterThanOrEqualTo(0m).WithMessage("Số tiền hoàn không được âm.");
    }
}
