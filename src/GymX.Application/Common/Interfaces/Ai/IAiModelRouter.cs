namespace GymX.Application.Common.Interfaces.Ai;

public sealed record AiRouteDecision(
    string RouteTier,
    bool EnableToolCalling);

public interface IAiModelRouter
{
    AiRouteDecision Route(string message, int historyCount);
}
