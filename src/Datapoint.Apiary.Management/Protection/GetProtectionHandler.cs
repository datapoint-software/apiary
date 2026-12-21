using Datapoint.Apiary.Cluster.Protection;
using Datapoint.Apiary.Cluster.State;
using Datapoint.Mediator;

namespace Datapoint.Apiary.Management.Protection;

public sealed class GetProtectionHandler(IClusterState cluster, IProtectionEnvironment environment, TimeProvider time) : IQueryHandler<GetProtection, ProtectionView>
{
    public async ValueTask<ProtectionView> HandleAsync(GetProtection query, CancellationToken cancellationToken = default)
    {
        var events = await environment.EventsAsync(cancellationToken);
        var state = cluster.Current;
        var now = time.GetUtcNow();
        var protection = ProtectionResolver.ClusterOf(state);
        var projects = state.Projects.Values.OrderBy(p => p.Name, StringComparer.OrdinalIgnoreCase)
            .Select(p => new ProjectProtectionView(p.Id, p.Name, p.Protection?.Level, p.Protection?.Mode, Active(p.Protection?.Attack, now)))
            .ToList();
        var routes = state.Routes.Values.OrderBy(r => r.Host, StringComparer.Ordinal).ThenBy(r => r.Path, StringComparer.Ordinal)
            .Select(r => Summary(state, r, now, environment.ReplicaAttack))
            .ToList();
        return new ProtectionView(
            protection.Level,
            protection.Mode,
            Active(protection.Attack, now),
            Active(environment.ReplicaAttack, now),
            protection.Limits,
            protection.Tls,
            protection.UnknownHosts,
            protection.Upgrade,
            environment.HasCountryFile,
            !environment.HasCountryFile && state.Routes.Values.Any(r => r.Protection?.Extras.Countries is not null),
            !state.TrustedProxies.IsEmpty,
            ProtectionStats.Of(events, state.Bans.Values.Count(b => b.IsActive(now))),
            projects,
            routes);
    }

    public static UnderAttack? Active(UnderAttack? attack, DateTimeOffset now) => attack is { } value && value.IsActive(now) ? value : null;

    private static RouteProtectionSummary Summary(ApiaryState state, Cluster.Routes.Route route, DateTimeOffset now, UnderAttack? replica)
    {
        var effective = ProtectionResolver.For(state, route, now, replica);
        return new RouteProtectionSummary(
            route.Id, route.ProjectId, route.Host, route.Path, effective.Level, effective.LevelSource, effective.Mode, effective.ModeSource, Active(route.Protection?.Attack, now),
            effective.Route.Overrides.Count, effective.Route.Exceptions.Count, ExtraNames(effective.Route.Extras));
    }

    public static IReadOnlyList<string> ExtraNames(RouteExtras extras)
    {
        var names = new List<string>();
        Add(names, extras.Countries is not null, "countries");
        Add(names, extras.Datacenter, "datacenter");
        Add(names, extras.SignIn is not null, "signIn");
        Add(names, extras.ClientCertificates is not null, "clientCertificates");
        Add(names, extras.Paths is not null, "paths");
        Add(names, extras.ContentSecurityPolicy is not null, "contentSecurityPolicy");
        Add(names, extras.Json is not null, "json");
        return names;
    }

    private static void Add(List<string> names, bool on, string name)
    {
        if (!on)
        {
            return;
        }

        names.Add(name);
    }
}
