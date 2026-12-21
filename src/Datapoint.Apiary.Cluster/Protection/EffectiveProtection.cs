namespace Datapoint.Apiary.Cluster.Protection;

public sealed record EffectiveProtection(
    AppliedLevel Level,
    ProtectionSource LevelSource,
    ProtectionMode Mode,
    ProtectionSource ModeSource,
    UnderAttack? Attack,
    RouteProtection Route)
{
    public bool Monitoring => Mode is ProtectionMode.Monitor;

    public bool IsOn(string protection) =>
        Route.Overrides.TryGetValue(protection, out var chosen) ? chosen.On : ProtectionCatalog.OnAt(protection, Level);
}
