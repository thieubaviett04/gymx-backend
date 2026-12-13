using FluentValidation;

namespace GymX.Application.Modules.AiConsultation.Commands.SendAiChat;

public sealed class SendAiChatCommandValidator : AbstractValidator<SendAiChatCommand>
{
    public SendAiChatCommandValidator()
    {
        RuleFor(cmd => cmd.Message)
            .NotEmpty().WithMessage("Vui lòng nhập nội dung câu hỏi.")
            .MaximumLength(1000).WithMessage("Nội dung tin nhắn quá dài.");
    }
}
