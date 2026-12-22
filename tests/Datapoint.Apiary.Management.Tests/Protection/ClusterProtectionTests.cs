using Datapoint.Apiary.Cluster.Protection;
using Datapoint.Apiary.Cluster.Routes;
using Datapoint.Apiary.Cluster.Users;
using Datapoint.Apiary.Management.Errors;
using Datapoint.Apiary.Management.Protection;
using Datapoint.Mediator.Authorization;
using static Datapoint.Apiary.Testing.Builders.StateBuilders;

namespace Datapoint.Apiary.Management.Tests.Protection;

public sealed class ClusterProtectionTests : IDisposable
{
    private readonly ManagementHost _host = new();

    public void Dispose() => _host.Dispose();

    [Fact]
    public async Task Under_attack_covers_the_cluster_until_it_ends()
    {
        _host.SignedIn();

        await _host.SendAsync(new StartClusterAttack(6));
        var attack = _host.State.Protection!.Attack!;
        await _host.SendAsync(new EndClusterAttack());

        Assert.Equal(TimeSpan.FromHours(6), attack.Until - attack.At);
        Assert.Null(_host.State.Protection.Attack);
    }

    [Fact]
    public async Task Under_attack_for_the_cluster_lasts_one_six_or_twenty_four_hours()
    {
        _host.SignedIn();

        Assert.Contains($"Hours: {ErrorCodes.ProtectionAttackHours}", await _host.ErrorsAsync(new StartClusterAttack(2)));
    }

    [Fact]
    public async Task An_operator_can_t_put_the_whole_cluster_under_attack()
    {
        _host.SignedIn(Role.Operator);

        await Assert.ThrowsAsync<AccessDeniedException>(() => _host.SendAsync(new StartClusterAttack(1)));
    }

    [Fact]
    public async Task Under_attack_covers_a_project_until_it_ends()
    {
        var project = _host.AProjectIn();
        _host.SignedIn(Role.Operator);

        await _host.SendAsync(new StartAttack(ProtectionScope.Project, project.Id, 1));
        Assert.NotNull(_host.State.Projects[project.Id].Protection!.Attack);

        await _host.SendAsync(new EndAttack(ProtectionScope.Project, project.Id));
        Assert.Null(_host.State.Projects[project.Id].Protection!.Attack);
    }

    [Fact]
    public async Task Under_attack_on_a_route_can_end_early()
    {
        var route = ARoute(_host.AProjectIn().Id);
        _host.Seed(new RouteSaved(route));
        _host.SignedIn(Role.Operator);

        await _host.SendAsync(new StartAttack(ProtectionScope.Route, route.Id, 24));
        await _host.SendAsync(new EndAttack(ProtectionScope.Route, route.Id));

        Assert.Null(_host.State.Routes[route.Id].Protection!.Attack);
    }

    [Fact]
    public async Task What_was_removed_meanwhile_is_reported()
    {
        _host.SignedIn();
        var route = ARoute(_host.AProjectIn().Id);
        _host.Seed(new RouteSaved(route));

        Assert.Equal(ErrorCodes.ProjectNotFound, await _host.FailureAsync(new SetProjectProtection(AnId(), ProtectionLevel.Basic)));
        Assert.Equal(ErrorCodes.ProtectionRuleNotFound, await _host.FailureAsync(new RemoveProtectionRule(AnId())));
        Assert.Equal(ErrorCodes.ProtectionRuleNotFound, await _host.FailureAsync(new UpdateProtectionRule(AnId(), "Gone", RulePathMode.Prefix, "/", RuleAction.Block)));
        Assert.Equal(ErrorCodes.ProtectionListNotFound, await _host.FailureAsync(new RemoveAddressList(AnId())));
        Assert.Equal(ErrorCodes.ProtectionExceptionNotFound, await _host.FailureAsync(new RemoveProtectionExemption(route.Id, AnId())));
    }

    [Fact]
    public async Task Connection_limits_change_without_changing_the_level()
    {
        _host.SignedIn();
        _host.Seed(new ClusterProtectionSaved(ClusterProtection.NewCluster with { Level = ProtectionLevel.Strict }));

        await _host.SendAsync(new SetConnectionProtection(20, 100, 500, 50, 64, TlsVersions.Tls13Only, UnknownHosts.NotFoundPage));

        var protection = _host.State.Protection!;
        Assert.Equal(new ConnectionLimits(20, 100, 500, 50, 64), protection.Limits);
        Assert.Equal((ProtectionLevel.Strict, TlsVersions.Tls13Only, UnknownHosts.NotFoundPage), (protection.Level, protection.Tls, protection.UnknownHosts));
    }

    [Fact]
    public async Task Connection_limits_that_would_cut_everyone_off_are_refused()
    {
        _host.SignedIn();

        var errors = await _host.ErrorsAsync(new SetConnectionProtection(0, -1, 1, 1, 1));

        Assert.Equal(5, errors.Count(e => e.EndsWith(ErrorCodes.Range, StringComparison.Ordinal)));
    }

    [Fact]
    public async Task An_address_list_is_removed()
    {
        _host.SignedIn();
        var id = await _host.SendAsync(new AddAddressList("Drop", "https://lists.example.com/drop.txt", AddressListPurpose.Flag));

        await _host.SendAsync(new RemoveAddressList(id));

        Assert.Empty(_host.State.AddressLists);
    }

    [Fact]
    public async Task A_rule_can_cover_one_project_and_look_at_a_header()
    {
        var project = _host.AProjectIn();
        _host.SignedIn();

        await _host.SendAsync(new AddProtectionRule("Old plugin", RulePathMode.Prefix, "/export", RuleAction.Block, ProjectId: project.Id, Header: " Content-Type ", HeaderValue: " xml "));

        var rule = Assert.Single(await _host.QueryAsync(new ListProtectionRules()));
        Assert.Equal((project.Id, "Content-Type", "xml"), (rule.ProjectId, rule.Header, rule.HeaderValue));
    }

    [Fact]
    public async Task The_deny_list_is_listed_newest_first()
    {
        _host.SignedIn();
        await _host.SendAsync(new AddDenyEntry("203.0.113.7", "First"));
        _host.Time.Advance(TimeSpan.FromMinutes(1));
        await _host.SendAsync(new AddDenyEntry("203.0.113.8", "Second"));

        Assert.Equal(["Second", "First"], (await _host.QueryAsync(new ListDenyList())).Select(e => e.Note));
    }

    [Theory]
    [InlineData("all")]
    [InlineData("rule:0193a4f2-0000-7000-8000-000000000001")]
    public async Task An_exception_can_cover_addresses(string skip)
    {
        var route = ARoute(_host.AProjectIn().Id);
        _host.Seed(new RouteSaved(route));
        _host.SignedIn();

        await _host.SendAsync(new AddProtectionExemption(route.Id, ExceptionKind.Addresses, skip, "Pentest", Addresses: [" 203.0.113.7 ", "198.51.100.0/24"]));

        Assert.Equal(["203.0.113.7", "198.51.100.0/24"], _host.State.Routes[route.Id].Protection!.Exceptions.Single().Addresses);
    }

    [Fact]
    public async Task An_exception_needs_something_to_cover()
    {
        var route = ARoute(_host.AProjectIn().Id);
        _host.Seed(new RouteSaved(route));
        _host.SignedIn();

        Assert.Contains($"Path: {ErrorCodes.PathInvalid}", await _host.ErrorsAsync(new AddProtectionExemption(route.Id, ExceptionKind.Path, "all", "Why", Path: "health")));
        Assert.Contains($"Addresses: {ErrorCodes.Required}", await _host.ErrorsAsync(new AddProtectionExemption(route.Id, ExceptionKind.Addresses, "all", "Why")));
        Assert.Contains($"Skip: {ErrorCodes.ProtectionUnknown}", await _host.ErrorsAsync(new AddProtectionExemption(route.Id, ExceptionKind.Path, "rule:nonsense", "Why", Path: "/")));
    }
}
