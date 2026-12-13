namespace GymX.Application.Common.Interfaces.Ai;

public sealed record PromptGuardResult(
    bool IsBlocked,
    string? BlockReason,
    string SanitizedInput);

public interface IPromptInjectionGuard
{
    PromptGuardResult Evaluate(string input);
}
