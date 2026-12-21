using Datapoint.Apiary.Cluster.State;

namespace Datapoint.Apiary.Cluster.Protection;

[StateSchema(6)]
public sealed record RouteProtectionSaved(Guid RouteId, RouteProtection Protection) : IStateChange
{
    public ApiaryState Apply(ApiaryState state) => state.Routes.TryGetValue(RouteId, out var route)
        ? state with { Routes = state.Routes.SetItem(RouteId, route with { Protection = Protection }) }
        : state;
}
