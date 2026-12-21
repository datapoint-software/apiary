using System.Collections.Frozen;

namespace Datapoint.Apiary.Proxy.Protection;

public sealed class ProtectionSnapshot
{
    public static ProtectionSnapshot Empty { get; } = new()
    {
        Index = -1,
        ValidUntil = DateTimeOffset.MinValue,
        ListsVersion = -1,
        LocalVersion = -1,
        Routes = FrozenDictionary<Guid, RoutePlan>.Empty,
        Deny = NetworkSet.Empty,
        Bans = NetworkSet.Empty,
        Blocked = NetworkSet.Empty,
        Flagged = NetworkSet.Empty,
        Datacenters = NetworkSet.Empty,
        HasDatacenters = false,
    };

    public required long Index { get; init; }

    public required DateTimeOffset ValidUntil { get; init; }

    public required int ListsVersion { get; init; }

    public required int LocalVersion { get; init; }

    public required FrozenDictionary<Guid, RoutePlan> Routes { get; init; }

    public required NetworkSet Deny { get; init; }

    public required NetworkSet Bans { get; init; }

    public required NetworkSet Blocked { get; init; }

    public required NetworkSet Flagged { get; init; }

    public required NetworkSet Datacenters { get; init; }

    public required bool HasDatacenters { get; init; }
}
