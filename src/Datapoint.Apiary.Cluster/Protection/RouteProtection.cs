using System.Collections.Immutable;

namespace Datapoint.Apiary.Cluster.Protection;

public sealed record RouteProtection
{
    public static RouteProtection Inherited { get; } = new();

    public ProtectionLevel? Level { get; init; }

    public ProtectionMode? Mode { get; init; }

    public UnderAttack? Attack { get; init; }

    public ImmutableDictionary<string, ProtectionOverride> Overrides { get; init; } = ImmutableDictionary<string, ProtectionOverride>.Empty;

    public ImmutableList<ProtectionExemption> Exceptions { get; init; } = [];

    public RouteExtras Extras { get; init; } = RouteExtras.None;
}
