namespace Datapoint.Apiary.Cluster.Protection;

public sealed record ProtectionExemption(
    Guid Id,
    ExceptionKind Kind,
    string? Path,
    IReadOnlyList<string>? Addresses,
    string Skip,
    string Note,
    DateTimeOffset At,
    string? By)
{
    public const string SkipAll = "all";
    public const string RulePrefix = "rule:";
}
