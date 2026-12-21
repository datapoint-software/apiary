namespace Datapoint.Apiary.Cluster.Protection;

public sealed record UnderAttack(DateTimeOffset At, DateTimeOffset Until, string? By)
{
    public bool IsActive(DateTimeOffset now) => now < Until;
}
