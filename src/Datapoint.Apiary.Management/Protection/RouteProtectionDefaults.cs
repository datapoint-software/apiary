using Datapoint.Apiary.Cluster.Protection;
using Datapoint.Apiary.Cluster.State;

namespace Datapoint.Apiary.Management.Protection;

public static class RouteProtectionDefaults
{
    public static RouteProtection? ForNew(ApiaryState state, ProtectionLevel? level = null)
    {
        var cluster = ProtectionResolver.ClusterOf(state);
        var enforce = cluster.Upgrade is not null && cluster.Mode is ProtectionMode.Monitor;
        if (!enforce && level is null)
        {
            return null;
        }

        return RouteProtection.Inherited with { Level = level, Mode = enforce ? ProtectionMode.Enforce : null };
    }
}
