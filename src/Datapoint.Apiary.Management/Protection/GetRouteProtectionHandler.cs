using Datapoint.Apiary.Cluster.Protection;
using Datapoint.Apiary.Cluster.State;
using Datapoint.Apiary.Management.Errors;
using Datapoint.Mediator;

namespace Datapoint.Apiary.Management.Protection;

public sealed class GetRouteProtectionHandler(IClusterState cluster, IProtectionEnvironment environment, TimeProvider time) : IQueryHandler<GetRouteProtection, RouteProtectionView>
{
    public ValueTask<RouteProtectionView> HandleAsync(GetRouteProtection query, CancellationToken cancellationToken = default)
    {
        var state = cluster.Current;
        if (!state.Routes.TryGetValue(query.RouteId, out var route))
        {
            throw ActionFailedException.NotFound(ErrorCodes.RouteNotFound);
        }

        var effective = ProtectionResolver.For(state, route, time.GetUtcNow(), environment.ReplicaAttack);
        var protections = ProtectionCatalog.All.Order(StringComparer.Ordinal)
            .Select(id => new ProtectionStateView(id, effective.IsOn(id), effective.Route.Overrides.ContainsKey(id), effective.Route.Overrides.GetValueOrDefault(id)?.Note))
            .ToList();
        return new(new RouteProtectionView(
            route.Id, route.Host, effective.Level, effective.LevelSource, effective.Mode, effective.ModeSource,
            effective.Route.Level, effective.Route.Mode, effective.Attack, protections, effective.Route.Exceptions, RouteExtrasView.Of(effective.Route.Extras),
            environment.HasCountryFile, state.SingleSignOn is not null, state.AddressLists.Values.Any(l => l.Purpose is AddressListPurpose.Datacenter),
            !state.TrustedProxies.IsEmpty));
    }
}
