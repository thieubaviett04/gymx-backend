using FluentValidation;

namespace GymX.Application.Modules.AiConsultation.Commands.StreamAiChat;

public sealed class StreamAiChatCommandValidator : AbstractValidator<StreamAiChatCommand>
{
    public StreamAiChatCommandValidator()
    {
        RuleFor(command => command.Message)
            .NotEmpty().WithMessage("Vui lòng nhập nội dung câu hỏi.")
            .MaximumLength(1000).WithMessage("Nội dung tin nhắn quá dài.");
    }
}
