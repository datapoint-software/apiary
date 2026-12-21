using System.Collections.Immutable;
using Datapoint.Apiary.Cluster.Projects;
using Datapoint.Apiary.Cluster.Protection;
using Datapoint.Apiary.Cluster.Routes;
using Datapoint.Apiary.Cluster.State;
using Datapoint.Apiary.Testing;
using Datapoint.Apiary.Testing.Builders;
using static Datapoint.Apiary.Testing.Builders.StateBuilders;

namespace Datapoint.Apiary.Cluster.Tests.Protection;

public sealed class ProtectionResolverTests
{
    private static readonly Project s_project = AProject();

    [Fact]
    public void A_route_follows_the_cluster_when_nothing_else_is_set()
    {
        var (state, route) = Cluster(ClusterProtection.NewCluster);

        var effective = ProtectionResolver.For(state, route, TestClock.Now);

        Assert.Equal((AppliedLevel.Standard, ProtectionSource.Cluster, ProtectionMode.Enforce), (effective.Level, effective.LevelSource, effective.Mode));
    }

    [Fact]
    public void A_project_level_wins_over_the_clusters()
    {
        var (state, route) = Cluster(ClusterProtection.NewCluster, project: new ScopeProtection { Level = ProtectionLevel.Strict });

        var effective = ProtectionResolver.For(state, route, TestClock.Now);

        Assert.Equal((AppliedLevel.Strict, ProtectionSource.Project), (effective.Level, effective.LevelSource));
    }

    [Fact]
    public void A_route_level_wins_over_its_projects()
    {
        var (state, route) = Cluster(ClusterProtection.NewCluster, new ScopeProtection { Level = ProtectionLevel.Strict }, new RouteProtection { Level = ProtectionLevel.Basic });

        var effective = ProtectionResolver.For(state, route, TestClock.Now);

        Assert.Equal((AppliedLevel.Basic, ProtectionSource.Route), (effective.Level, effective.LevelSource));
    }

    [Fact]
    public void Modes_cascade_apart_from_levels()
    {
        var (state, route) = Cluster(ClusterProtection.NewCluster, new ScopeProtection { Mode = ProtectionMode.Monitor }, new RouteProtection { Level = ProtectionLevel.Strict });

        var effective = ProtectionResolver.For(state, route, TestClock.Now);

        Assert.Equal((ProtectionMode.Monitor, ProtectionSource.Project), (effective.Mode, effective.ModeSource));
    }

    [Fact]
    public void Under_attack_raises_routes_that_arent_off()
    {
        var attack = new UnderAttack(TestClock.Now, TestClock.Now.AddHours(1), null);
        var (state, route) = Cluster(ClusterProtection.NewCluster with { Attack = attack });

        var effective = ProtectionResolver.For(state, route, TestClock.Now);

        Assert.Equal((AppliedLevel.UnderAttack, attack), (effective.Level, effective.Attack));
    }

    [Fact]
    public void Under_attack_leaves_routes_set_to_off()
    {
        var attack = new UnderAttack(TestClock.Now, TestClock.Now.AddHours(1), null);
        var (state, route) = Cluster(ClusterProtection.NewCluster with { Attack = attack }, route: new RouteProtection { Level = ProtectionLevel.Off });

        Assert.Equal(AppliedLevel.Off, ProtectionResolver.For(state, route, TestClock.Now).Level);
    }

    [Fact]
    public void Under_attack_ends_by_itself()
    {
        var (state, route) = Cluster(ClusterProtection.NewCluster with { Attack = new UnderAttack(TestClock.Now, TestClock.Now.AddHours(1), null) });

        Assert.Equal(AppliedLevel.Standard, ProtectionResolver.For(state, route, TestClock.Now.AddHours(1)).Level);
    }

    [Fact]
    public void A_replicas_own_under_attack_applies_without_the_state()
    {
        var (state, route) = Cluster(ClusterProtection.NewCluster);

        var effective = ProtectionResolver.For(state, route, TestClock.Now, new UnderAttack(TestClock.Now, TestClock.Now.AddHours(1), null));

        Assert.Equal(AppliedLevel.UnderAttack, effective.Level);
    }

    [Fact]
    public void A_single_protection_turned_off_on_a_route_stays_off()
    {
        var overrides = ImmutableDictionary<string, ProtectionOverride>.Empty.Add(ProtectionCatalog.Cookies, new ProtectionOverride(false, null));
        var (state, route) = Cluster(ClusterProtection.NewCluster, route: new RouteProtection { Level = ProtectionLevel.Strict, Overrides = overrides });

        var effective = ProtectionResolver.For(state, route, TestClock.Now);

        Assert.Equal((false, true), (effective.IsOn(ProtectionCatalog.Cookies), effective.IsOn(ProtectionCatalog.Frames)));
    }

    [Theory]
    [InlineData(AppliedLevel.Off, ProtectionCatalog.Files, false)]
    [InlineData(AppliedLevel.Basic, ProtectionCatalog.Files, true)]
    [InlineData(AppliedLevel.Basic, ProtectionCatalog.Scanners, false)]
    [InlineData(AppliedLevel.Standard, ProtectionCatalog.Scanners, true)]
    [InlineData(AppliedLevel.Standard, ProtectionCatalog.Scripted, false)]
    [InlineData(AppliedLevel.Strict, ProtectionCatalog.Scripted, true)]
    [InlineData(AppliedLevel.Strict, ProtectionCatalog.Challenge, false)]
    [InlineData(AppliedLevel.UnderAttack, ProtectionCatalog.Challenge, true)]
    public void Each_level_turns_on_its_protections(AppliedLevel level, string protection, bool on) =>
        Assert.Equal(on, ProtectionCatalog.OnAt(protection, level));

    private static (ApiaryState State, Route Route) Cluster(ClusterProtection cluster, ScopeProtection? project = null, RouteProtection? route = null)
    {
        var saved = ARoute(s_project.Id) with { Protection = route };
        var state = ApiaryState.Empty.With(new ClusterProtectionSaved(cluster), new ProjectSaved(s_project with { Protection = project }), new RouteSaved(saved));
        return (state, saved);
    }
}
