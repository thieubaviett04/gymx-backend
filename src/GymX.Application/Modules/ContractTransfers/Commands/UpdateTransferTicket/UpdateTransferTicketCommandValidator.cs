using FluentValidation;

namespace GymX.Application.Modules.ContractTransfers.Commands.UpdateTransferTicket;

public sealed class UpdateTransferTicketCommandValidator : AbstractValidator<UpdateTransferTicketCommand>
{
    public UpdateTransferTicketCommandValidator()
    {
        RuleFor(x => x.TicketId)
            .NotEmpty().WithMessage("Mã phiếu sang nhượng không được để trống.");

        RuleFor(x => x.FeePayer)
            .Must(payer => string.IsNullOrWhiteSpace(payer) ||
                           string.Equals(payer.Trim(), "SENDER", StringComparison.OrdinalIgnoreCase) ||
                           string.Equals(payer.Trim(), "RECIPIENT", StringComparison.OrdinalIgnoreCase))
            .WithMessage("Người chịu phí chỉ chấp nhận SENDER hoặc RECIPIENT.");
    }
}
