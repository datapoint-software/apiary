using Datapoint.Apiary.Cluster.Routes;
using Datapoint.Apiary.Cluster.State;

namespace Datapoint.Apiary.Cluster.Protection;

public static class ProtectionResolver
{
    public static ClusterProtection ClusterOf(ApiaryState state) => state.Protection ?? ClusterProtection.Upgraded;

    public static EffectiveProtection For(ApiaryState state, Route route, DateTimeOffset now, UnderAttack? local = null)
    {
        var cluster = ClusterOf(state);
        var project = state.Projects.TryGetValue(route.ProjectId, out var found) ? found.Protection ?? ScopeProtection.Inherited : ScopeProtection.Inherited;
        var own = route.Protection ?? RouteProtection.Inherited;
        var (level, levelSource) = own.Level is { } routeLevel ? (routeLevel, ProtectionSource.Route)
            : project.Level is { } projectLevel ? (projectLevel, ProtectionSource.Project)
            : (cluster.Level, ProtectionSource.Cluster);
        var (mode, modeSource) = own.Mode is { } routeMode ? (routeMode, ProtectionSource.Route)
            : project.Mode is { } projectMode ? (projectMode, ProtectionSource.Project)
            : (cluster.Mode, ProtectionSource.Cluster);
        var attack = level is ProtectionLevel.Off ? null : ActiveAttack(now, own.Attack, project.Attack, cluster.Attack, local);
        var applied = attack is null ? (AppliedLevel)level : AppliedLevel.UnderAttack;
        return new EffectiveProtection(applied, levelSource, mode, modeSource, attack, own);
    }

    private static UnderAttack? ActiveAttack(DateTimeOffset now, params UnderAttack?[] attacks) =>
        attacks.Where(a => a is not null && a.IsActive(now)).MaxBy(a => a!.Until);
}
