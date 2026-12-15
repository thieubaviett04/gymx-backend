namespace GymX.Infrastructure.Services.Ai;

public interface IAiSystemPromptBuilder
{
    string BuildSystemPrompt(
        AiRagResult ragResult,
        bool allowBookingTool,
        bool bookingAlreadyCompletedInSession);
}
