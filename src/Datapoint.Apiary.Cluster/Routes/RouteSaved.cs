using Datapoint.Apiary.Cluster.State;

namespace Datapoint.Apiary.Cluster.Routes;

public sealed record RouteSaved(Route Route) : IStateChange
{
    public ApiaryState Apply(ApiaryState state) => state with { Routes = state.Routes.SetItem(Route.Id, Kept(state)) };

    private Route Kept(ApiaryState state) =>
        Route.Protection is null && state.Routes.TryGetValue(Route.Id, out var existing) ? Route with { Protection = existing.Protection } : Route;
}
