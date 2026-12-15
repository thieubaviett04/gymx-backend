namespace GymX.Infrastructure.Services.Ai;

public sealed record PromptGuardResult(
    bool IsBlocked,
    string? BlockReason,
    string SanitizedInput);

public interface IPromptInjectionGuard
{
    PromptGuardResult Evaluate(string input);
}
