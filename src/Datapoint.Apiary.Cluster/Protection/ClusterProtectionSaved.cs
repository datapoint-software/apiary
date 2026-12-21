using Datapoint.Apiary.Cluster.State;

namespace Datapoint.Apiary.Cluster.Protection;

[StateSchema(6)]
public sealed record ClusterProtectionSaved(ClusterProtection Protection) : IStateChange
{
    public ApiaryState Apply(ApiaryState state) => state with { Protection = Protection };
}
