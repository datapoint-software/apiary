using Datapoint.Apiary.Cluster.State;

namespace Datapoint.Apiary.Cluster.Protection;

[StateSchema(6)]
public sealed record AddressListSaved(AddressList List) : IStateChange
{
    public ApiaryState Apply(ApiaryState state) => state with { AddressLists = state.AddressLists.SetItem(List.Id, List) };
}
