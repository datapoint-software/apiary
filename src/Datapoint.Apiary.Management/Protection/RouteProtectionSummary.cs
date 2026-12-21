using Datapoint.Apiary.Cluster.Protection;

namespace Datapoint.Apiary.Management.Protection;

public sealed record RouteProtectionSummary(
    Guid RouteId,
    Guid ProjectId,
    string Host,
    string Path,
    AppliedLevel Level,
    ProtectionSource LevelSource,
    ProtectionMode Mode,
    ProtectionSource ModeSource,
    UnderAttack? Attack,
    int Overrides,
    int Exceptions,
    IReadOnlyList<string> Extras);
