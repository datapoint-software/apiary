namespace Datapoint.Apiary.Cluster.Protection;

public sealed record ProtectionRule(
    Guid Id,
    string Name,
    Guid? ProjectId,
    string? Method,
    RulePathMode PathMode,
    string Path,
    string? Header,
    string? HeaderValue,
    RuleAction Action,
    bool Monitor,
    DateTimeOffset? Until,
    DateTimeOffset At,
    string? By)
{
    public const int MaximumRules = 200;

    public bool IsActive(DateTimeOffset now) => Until is not { } until || now < until;
}
