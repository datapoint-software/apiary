namespace Datapoint.Apiary.Cluster.Protection;

public sealed record DenyEntry(Guid Id, string Range, string Note, DateTimeOffset At, string? By, DateTimeOffset? Until);
