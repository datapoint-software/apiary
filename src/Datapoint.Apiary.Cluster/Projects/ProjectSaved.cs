using Datapoint.Apiary.Cluster.State;

namespace Datapoint.Apiary.Cluster.Projects;

public sealed record ProjectSaved(Project Project) : IStateChange
{
    public ApiaryState Apply(ApiaryState state) => state with { Projects = state.Projects.SetItem(Project.Id, Kept(state)) };

    private Project Kept(ApiaryState state) =>
        Project.Protection is null && state.Projects.TryGetValue(Project.Id, out var existing) ? Project with { Protection = existing.Protection } : Project;
}
