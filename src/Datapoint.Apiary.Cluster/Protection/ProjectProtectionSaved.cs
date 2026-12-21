using Datapoint.Apiary.Cluster.State;

namespace Datapoint.Apiary.Cluster.Protection;

[StateSchema(6)]
public sealed record ProjectProtectionSaved(Guid ProjectId, ScopeProtection Protection) : IStateChange
{
    public ApiaryState Apply(ApiaryState state) => state.Projects.TryGetValue(ProjectId, out var project)
        ? state with { Projects = state.Projects.SetItem(ProjectId, project with { Protection = Protection }) }
        : state;
}
