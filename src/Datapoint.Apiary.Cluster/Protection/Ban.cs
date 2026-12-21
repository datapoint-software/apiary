namespace Datapoint.Apiary.Cluster.Protection;

public sealed record Ban(
    string Network,
    string Reason,
    Guid? RouteId,
    int Strikes,
    DateTimeOffset At,
    DateTimeOffset Until,
    string? By = null,
    string? Note = null)
{
    public const string Manual = "manual";
    public const int MaximumBans = 100_000;
    public static readonly TimeSpan StrikeMemory = TimeSpan.FromDays(1);

    public bool IsActive(DateTimeOffset now) => now < Until;
}
