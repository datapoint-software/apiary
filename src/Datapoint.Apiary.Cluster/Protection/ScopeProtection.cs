namespace Datapoint.Apiary.Cluster.Protection;

public sealed record ScopeProtection
{
    public static ScopeProtection Inherited { get; } = new();

    public ProtectionLevel? Level { get; init; }

    public ProtectionMode? Mode { get; init; }

    public UnderAttack? Attack { get; init; }
}
