using Datapoint.Apiary.Cluster.Projects;
using Datapoint.Apiary.Cluster.Protection;
using Datapoint.Apiary.Cluster.Replicas;
using Datapoint.Apiary.Cluster.Routes;
using Datapoint.Apiary.Cluster.State;
using Datapoint.Apiary.Testing;
using Datapoint.Apiary.Testing.Builders;
using static Datapoint.Apiary.Testing.Builders.StateBuilders;

namespace Datapoint.Apiary.Cluster.Tests.Protection;

public sealed class ProtectionChangesTests
{
    [Fact]
    public void A_cluster_without_protection_settings_monitors_at_standard()
    {
        var cluster = ProtectionResolver.ClusterOf(ApiaryState.Empty);

        Assert.Equal((ProtectionLevel.Standard, ProtectionMode.Monitor), (cluster.Level, cluster.Mode));
    }

    [Fact]
    public void Saving_a_routes_protection_changes_only_its_protection()
    {
        var project = AProject();
        var route = ARoute(project.Id);
        var protection = new RouteProtection { Level = ProtectionLevel.Strict };

        var state = ApiaryState.Empty.With(new ProjectSaved(project), new RouteSaved(route), new RouteProtectionSaved(route.Id, protection));

        Assert.Equal(route with { Protection = protection }, state.Routes[route.Id]);
    }

    [Fact]
    public void Saving_a_route_keeps_its_protection()
    {
        var project = AProject();
        var route = ARoute(project.Id);
        var protection = new RouteProtection { Level = ProtectionLevel.Basic };

        var state = ApiaryState.Empty.With(new ProjectSaved(project), new RouteSaved(route), new RouteProtectionSaved(route.Id, protection), new RouteSaved(route with { TimeoutSeconds = 60 }));

        Assert.Equal(protection, state.Routes[route.Id].Protection);
    }

    [Fact]
    public void Saving_a_project_keeps_its_protection()
    {
        var project = AProject();
        var protection = new ScopeProtection { Level = ProtectionLevel.Strict };

        var state = ApiaryState.Empty.With(new ProjectSaved(project), new ProjectProtectionSaved(project.Id, protection), new ProjectSaved(project with { Name = "Renamed" }));

        Assert.Equal(protection, state.Projects[project.Id].Protection);
    }

    [Fact]
    public void Protecting_a_deleted_route_changes_nothing()
    {
        var state = ApiaryState.Empty.With(new RouteProtectionSaved(AnId(), new RouteProtection { Level = ProtectionLevel.Off }));

        Assert.Empty(state.Routes);
    }

    [Fact]
    public void A_later_ban_for_the_same_network_extends_it()
    {
        var first = new Ban("203.0.113.7", ProtectionCatalog.Scanners, null, 1, TestClock.Now, TestClock.Now.AddMinutes(15));
        var second = first with { Strikes = 2, Until = TestClock.Now.AddHours(1) };

        var state = ApiaryState.Empty.With(new BansAdded([first]), new BansAdded([second]));

        Assert.Equal(second, Assert.Single(state.Bans).Value);
    }

    [Fact]
    public void An_earlier_ban_for_the_same_network_doesnt_shorten_it()
    {
        var longer = new Ban("203.0.113.7", ProtectionCatalog.Scanners, null, 2, TestClock.Now, TestClock.Now.AddHours(1));

        var state = ApiaryState.Empty.With(new BansAdded([longer]), new BansAdded([longer with { Strikes = 1, Until = TestClock.Now.AddMinutes(15) }]));

        Assert.Equal(longer, state.Bans["203.0.113.7"]);
    }

    [Fact]
    public void Bans_that_ended_a_day_ago_are_forgotten()
    {
        var old = new Ban("203.0.113.7", ProtectionCatalog.Scanners, null, 1, TestClock.Now.AddDays(-2), TestClock.Now.AddDays(-2).AddMinutes(15));
        var recent = new Ban("198.51.100.1", ProtectionCatalog.Logins, null, 1, TestClock.Now, TestClock.Now.AddMinutes(15));

        var state = ApiaryState.Empty.With(new BansAdded([old]), new BansAdded([recent]));

        Assert.Equal(["198.51.100.1"], state.Bans.Keys);
    }

    [Fact]
    public void Lifting_a_ban_removes_it()
    {
        var ban = new Ban("203.0.113.7", Ban.Manual, null, 1, TestClock.Now, TestClock.Now.AddDays(1));

        var state = ApiaryState.Empty.With(new BansAdded([ban]), new BanLifted(ban.Network));

        Assert.Empty(state.Bans);
    }

    [Fact]
    public void A_new_cluster_enforces_standard() =>
        Assert.Equal(ClusterProtection.NewCluster, ApiaryState.Empty.With(new ClusterCreated(AnId(), new ClusterCa("pem", "key", TestClock.Now.AddYears(1)))).Protection);

    [Fact]
    public void An_upgraded_cluster_starts_monitoring_once_every_replica_has_it()
    {
        var upgraded = ApiaryState.Empty with { ClusterId = AnId() };

        var protection = ProtectionInitializer.Initialized(upgraded, TestClock.Now, "1.0.0", "key");

        Assert.Equal((true, ProtectionMode.Monitor, TestClock.Now, "key"), (ProtectionInitializer.IsDue(upgraded), protection.Mode, protection.Upgrade?.At, protection.ChallengeKey));
    }

    [Fact]
    public void A_new_cluster_gets_a_challenge_key_without_an_upgrade_marker()
    {
        var created = ApiaryState.Empty.With(new ClusterCreated(AnId(), new ClusterCa("pem", "key", TestClock.Now.AddYears(1))));

        var protection = ProtectionInitializer.Initialized(created, TestClock.Now, "1.0.0", "key");

        Assert.Equal((ProtectionMode.Enforce, null, false), (protection.Mode, protection.Upgrade, ProtectionInitializer.IsDue(created.With(new ClusterProtectionSaved(protection)))));
    }

    [Fact]
    public void Protection_changes_need_every_replica_on_the_sixth_schema() =>
        Assert.Equal(6, StateSchema.Required(AnEntry(new BanLifted("203.0.113.7"))));
}
