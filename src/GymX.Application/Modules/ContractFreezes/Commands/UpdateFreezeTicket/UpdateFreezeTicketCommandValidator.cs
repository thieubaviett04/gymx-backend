using FluentValidation;

namespace GymX.Application.Modules.ContractFreezes.Commands.UpdateFreezeTicket;

public sealed class UpdateFreezeTicketCommandValidator : AbstractValidator<UpdateFreezeTicketCommand>
{
    public UpdateFreezeTicketCommandValidator()
    {
        RuleFor(x => x.TicketId)
            .NotEmpty().WithMessage("Mã phiếu bảo lưu không được để trống.");

        RuleFor(x => x.FreezeDays)
            .GreaterThanOrEqualTo(0).WithMessage("Số ngày bảo lưu không được âm.");

        RuleFor(x => x.ResumeDate)
            .GreaterThanOrEqualTo(x => x.FreezeStartDate)
            .WithMessage("Ngày tập lại dự kiến không được nhỏ hơn ngày bắt đầu bảo lưu.");
    }
}
