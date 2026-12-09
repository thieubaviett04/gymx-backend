using FluentValidation;

namespace GymX.Application.Modules.ContractCancellations.Commands.CreateCancellationTicket;

public sealed class CreateCancellationTicketCommandValidator : AbstractValidator<CreateCancellationTicketCommand>
{
    public CreateCancellationTicketCommandValidator()
    {
        RuleFor(x => x.MemberId)
            .NotEmpty().WithMessage("ID hội viên không được để trống.");

        RuleFor(x => x.PackageId)
            .NotEmpty().WithMessage("ID hợp đồng không được để trống.");

        RuleFor(x => x.CancelFee)
            .GreaterThanOrEqualTo(0m).WithMessage("Phí hủy hợp đồng không được âm.");

        RuleFor(x => x.RefundAmount)
            .GreaterThanOrEqualTo(0m).WithMessage("Số tiền hoàn không được âm.");

        RuleFor(x => x.Reason)
            .MaximumLength(500).WithMessage("Lý do hủy tối đa 500 ký tự.");
    }
}
