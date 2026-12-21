using Datapoint.Apiary.Cluster.State;

namespace Datapoint.Apiary.Cluster.Protection;

[StateSchema(6)]
public sealed record DenyEntrySaved(DenyEntry Entry) : IStateChange
{
    public ApiaryState Apply(ApiaryState state) => state with { DenyList = state.DenyList.SetItem(Entry.Id, Entry) };
}
