using Datapoint.Apiary.Cluster.State;

namespace Datapoint.Apiary.Cluster.Protection;

[StateSchema(6)]
public sealed record AddressListRemoved(Guid ListId) : IStateChange
{
    public ApiaryState Apply(ApiaryState state) => state with { AddressLists = state.AddressLists.Remove(ListId) };
}
