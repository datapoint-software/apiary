using Datapoint.Apiary.Cluster.State;

namespace Datapoint.Apiary.Cluster.Protection;

[StateSchema(6)]
public sealed record BanLifted(string Network) : IStateChange
{
    public ApiaryState Apply(ApiaryState state) => state with { Bans = state.Bans.Remove(Network) };
}
