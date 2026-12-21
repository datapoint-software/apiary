using Datapoint.Apiary.Cluster.State;

namespace Datapoint.Apiary.Cluster.Protection;

[StateSchema(6)]
public sealed record DenyEntryRemoved(Guid EntryId) : IStateChange
{
    public ApiaryState Apply(ApiaryState state) => state with { DenyList = state.DenyList.Remove(EntryId) };
}
