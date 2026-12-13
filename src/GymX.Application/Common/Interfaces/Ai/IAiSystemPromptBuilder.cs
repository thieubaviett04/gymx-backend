namespace GymX.Application.Common.Interfaces.Ai;

public interface IAiSystemPromptBuilder
{
    string BuildSystemPrompt(
        AiRagResult ragResult,
        bool allowBookingTool,
        bool bookingAlreadyCompletedInSession);
}
