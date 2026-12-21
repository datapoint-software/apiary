using Datapoint.Apiary.Cluster.Protection;
using Datapoint.Apiary.Cluster.Routes;
using Datapoint.Apiary.Cluster.Users;
using Datapoint.Apiary.Management.Errors;
using Datapoint.Apiary.Management.Protection;
using Datapoint.Apiary.Management.Routes;
using Datapoint.Mediator.Authorization;
using static Datapoint.Apiary.Testing.Builders.StateBuilders;

namespace Datapoint.Apiary.Management.Tests.Protection;

public sealed class ProtectionActionsTests : IDisposable
{
    private readonly ManagementHost _host = new();

    public void Dispose() => _host.Dispose();

    private Route ARouteIn()
    {
        var project = _host.AProjectIn();
        var route = ARoute(project.Id);
        _host.Seed(new RouteSaved(route));
        return route;
    }

    [Fact]
    public async Task An_administrator_turns_protection_on_after_an_upgrade()
    {
        _host.SignedIn();
        _host.Seed(new ClusterProtectionSaved(ClusterProtection.Upgraded with { Upgrade = new ProtectionUpgrade(_host.Time.GetUtcNow(), "1.0.0") }));

        await _host.SendAsync(new SetClusterProtection(ProtectionLevel.Standard, ProtectionMode.Enforce));

        Assert.Equal(ProtectionMode.Enforce, _host.State.Protection!.Mode);
        Assert.NotNull(_host.State.Protection.Upgrade);
    }

    [Fact]
    public async Task An_operator_can_t_change_the_cluster_s_protection()
    {
        _host.SignedIn(Role.Operator);

        await Assert.ThrowsAsync<AccessDeniedException>(() => _host.SendAsync(new SetClusterProtection(ProtectionLevel.Off, ProtectionMode.Enforce)));
    }

    [Fact]
    public async Task An_operator_turns_a_route_s_protection_off()
    {
        var route = ARouteIn();
        _host.SignedIn(Role.Operator);

        await _host.SendAsync(new SetRouteProtection(route.Id, ProtectionLevel.Off));

        Assert.Equal(ProtectionLevel.Off, _host.State.Routes[route.Id].Protection!.Level);
    }

    [Fact]
    public async Task A_viewer_can_t_change_a_route_s_protection()
    {
        var route = ARouteIn();
        _host.SignedIn(Role.Viewer);

        await Assert.ThrowsAsync<AccessDeniedException>(() => _host.SendAsync(new SetRouteProtection(route.Id, ProtectionLevel.Off)));
    }

    [Fact]
    public async Task A_project_s_level_reaches_its_routes()
    {
        var route = ARouteIn();
        _host.SignedIn();

        await _host.SendAsync(new SetProjectProtection(route.ProjectId, ProtectionLevel.Strict));
        var view = await _host.QueryAsync(new GetRouteProtection(route.Id));

        Assert.Equal(AppliedLevel.Strict, view.Level);
        Assert.Equal(ProtectionSource.Project, view.LevelSource);
    }

    [Fact]
    public async Task A_missing_route_is_reported()
    {
        _host.SignedIn();

        Assert.Equal(ErrorCodes.RouteNotFound, await _host.FailureAsync(new SetRouteProtection(AnId(), ProtectionLevel.Basic)));
    }

    [Fact]
    public async Task An_override_turns_one_protection_off_and_back()
    {
        var route = ARouteIn();
        _host.SignedIn();

        await _host.SendAsync(new SetProtectionOverride(route.Id, "cookies", false, "The app sets its own"));
        Assert.False((await _host.QueryAsync(new GetRouteProtection(route.Id))).Protections.Single(p => p.Id == "cookies").On);

        await _host.SendAsync(new SetProtectionOverride(route.Id, "cookies", null));
        Assert.Empty(_host.State.Routes[route.Id].Protection!.Overrides);
    }

    [Fact]
    public async Task An_unknown_protection_is_refused()
    {
        var route = ARouteIn();
        _host.SignedIn();

        Assert.Contains($"Protection: {ErrorCodes.ProtectionUnknown}", await _host.ErrorsAsync(new SetProtectionOverride(route.Id, "telepathy", false)));
    }

    [Fact]
    public async Task An_exception_for_a_path_is_added_and_removed()
    {
        var route = ARouteIn();
        _host.SignedIn(Role.Operator);

        var id = await _host.SendAsync(new AddProtectionExemption(route.Id, ExceptionKind.Path, "scripted", "Uptime monitor", Path: "/health"));
        Assert.Equal("/health", _host.State.Routes[route.Id].Protection!.Exceptions.Single().Path);

        await _host.SendAsync(new RemoveProtectionExemption(route.Id, id));
        Assert.Empty(_host.State.Routes[route.Id].Protection!.Exceptions);
    }

    [Fact]
    public async Task An_exception_needs_a_note()
    {
        var route = ARouteIn();
        _host.SignedIn();

        Assert.Contains($"Note: {ErrorCodes.Required}", await _host.ErrorsAsync(new AddProtectionExemption(route.Id, ExceptionKind.Addresses, "all", " ", Addresses: ["203.0.113.7"])));
    }

    [Fact]
    public async Task Under_attack_ends_by_itself()
    {
        var route = ARouteIn();
        _host.SignedIn(Role.Operator);

        await _host.SendAsync(new StartAttack(ProtectionScope.Route, route.Id, 1));
        Assert.Equal(AppliedLevel.UnderAttack, (await _host.QueryAsync(new GetRouteProtection(route.Id))).Level);

        _host.Time.Advance(TimeSpan.FromHours(1.5));
        Assert.Equal(AppliedLevel.Standard, (await _host.QueryAsync(new GetRouteProtection(route.Id))).Level);
    }

    [Fact]
    public async Task Under_attack_lasts_one_six_or_twenty_four_hours()
    {
        var route = ARouteIn();
        _host.SignedIn();

        Assert.Contains($"Hours: {ErrorCodes.ProtectionAttackHours}", await _host.ErrorsAsync(new StartAttack(ProtectionScope.Route, route.Id, 48)));
    }

    [Fact]
    public async Task The_deny_list_refuses_everything_only_by_mistake()
    {
        _host.SignedIn();

        Assert.Contains($"Range: {ErrorCodes.ProtectionDenyEverything}", await _host.ErrorsAsync(new AddDenyEntry("0.0.0.0/0", "Oops")));
    }

    [Fact]
    public async Task An_administrator_denies_a_range_and_removes_it()
    {
        _host.SignedIn();

        var id = await _host.SendAsync(new AddDenyEntry(" 203.0.113.0/24 ", "Scanner"));
        Assert.Equal("203.0.113.0/24", _host.State.DenyList[id].Range);
        Assert.Contains($"Range: {ErrorCodes.ProtectionDenyDuplicate}", await _host.ErrorsAsync(new AddDenyEntry("203.0.113.0/24", "Again")));

        await _host.SendAsync(new RemoveDenyEntry(id));
        Assert.Empty(_host.State.DenyList);
    }

    [Fact]
    public async Task An_operator_can_t_change_the_deny_list()
    {
        _host.SignedIn(Role.Operator);

        await Assert.ThrowsAsync<AccessDeniedException>(() => _host.SendAsync(new AddDenyEntry("203.0.113.7", "Scanner")));
    }

    [Fact]
    public async Task An_operator_bans_an_address_and_lifts_the_ban()
    {
        _host.SignedIn(Role.Operator);

        await _host.SendAsync(new AddBan("203.0.113.7", 24, "Brute force"));
        var ban = Assert.Single(await _host.QueryAsync(new ListBans()));
        Assert.Equal(Ban.Manual, ban.Reason);

        await _host.SendAsync(new LiftBan("203.0.113.7"));
        Assert.Empty(await _host.QueryAsync(new ListBans()));
    }

    [Theory]
    [InlineData("203.0.113.0/16")]
    [InlineData("203.0.113.7/24")]
    [InlineData("2001:db8::1")]
    [InlineData("2001:db8::/48")]
    public async Task Only_an_address_a_24_or_a_64_can_be_banned(string network)
    {
        _host.SignedIn();

        Assert.Contains($"Network: {ErrorCodes.ProtectionBanNetwork}", await _host.ErrorsAsync(new AddBan(network, 1)));
    }

    [Fact]
    public async Task A_rule_is_added_changed_and_removed()
    {
        _host.SignedIn();

        var id = await _host.SendAsync(new AddProtectionRule("Old plugin", RulePathMode.Prefix, "/wp-admin", RuleAction.Block, Method: "post"));
        Assert.Equal("POST", _host.State.ProtectionRules[id].Method);

        await _host.SendAsync(new UpdateProtectionRule(id, "Old plugin", RulePathMode.Regex, "^/api/v[12]/export", RuleAction.Ban, Monitor: true));
        Assert.Equal(RuleAction.Ban, _host.State.ProtectionRules[id].Action);

        await _host.SendAsync(new RemoveProtectionRule(id));
        Assert.Empty(_host.State.ProtectionRules);
    }

    [Theory]
    [InlineData("(?=admin)")]
    [InlineData("(a)\\1")]
    [InlineData("[")]
    public async Task A_regular_expression_that_could_backtrack_is_refused(string pattern)
    {
        _host.SignedIn();

        Assert.Contains($"Path: {ErrorCodes.ProtectionRuleRegex}", await _host.ErrorsAsync(new AddProtectionRule("Bad", RulePathMode.Regex, pattern, RuleAction.Block)));
    }

    [Fact]
    public async Task An_address_list_must_be_https()
    {
        _host.SignedIn();

        Assert.Contains($"Url: {ErrorCodes.ProtectionListUrl}", await _host.ErrorsAsync(new AddAddressList("Drop", "http://lists.example.com/drop.txt", AddressListPurpose.Block)));
    }

    [Fact]
    public async Task An_administrator_adds_an_address_list()
    {
        _host.SignedIn();

        var id = await _host.SendAsync(new AddAddressList("Drop", "https://lists.example.com/drop.txt", AddressListPurpose.Flag));

        var list = Assert.Single(await _host.QueryAsync(new ListAddressLists()));
        Assert.Equal(id, list.Id);
        Assert.Null(list.LoadedAt);
    }

    [Fact]
    public async Task Blocking_datacenters_needs_a_datacenter_list()
    {
        var route = ARouteIn();
        _host.SignedIn();

        Assert.Contains($"Datacenter: {ErrorCodes.ProtectionNoDatacenterList}", await _host.ErrorsAsync(new SetRouteExtras(route.Id, Datacenter: true)));
    }

    [Fact]
    public async Task Countries_need_a_country_file()
    {
        var route = ARouteIn();
        _host.SignedIn();

        Assert.Contains(
            $"Countries.Codes: {ErrorCodes.ProtectionNoCountryFile}",
            await _host.ErrorsAsync(new SetRouteExtras(route.Id, Countries: new CountryRule(CountryMode.Allow, ["PT"]))));
    }

    [Fact]
    public async Task Extras_keep_only_the_paths_given()
    {
        var route = ARouteIn();
        _host.SignedIn();

        await _host.SendAsync(new SetRouteExtras(route.Id, Paths: [" /api ", "/health"], Json: new JsonLimits(32, 512)));

        var extras = _host.State.Routes[route.Id].Protection!.Extras;
        Assert.Equal(["/api", "/health"], extras.Paths);
        Assert.Equal(new JsonLimits(32, 512), extras.Json);
    }

    [Fact]
    public async Task Signing_everyone_out_replaces_only_the_route_s_cookie_key()
    {
        var route = ARouteIn();
        var gate = new SignInGate(["admins"], SendIdentity: true, Convert.ToBase64String(new byte[32]));
        _host.Seed(new RouteProtectionSaved(route.Id, new RouteProtection { Extras = new RouteExtras { SignIn = gate } }));
        _host.SignedIn();

        await _host.SendAsync(new SignOutRoute(route.Id));

        var signIn = _host.State.Routes[route.Id].Protection!.Extras.SignIn!;
        Assert.Equal((gate.Groups, gate.SendIdentity), (signIn.Groups, signIn.SendIdentity));
        Assert.NotEqual(gate.CookieKey, signIn.CookieKey);
    }

    [Fact]
    public async Task Signing_everyone_out_needs_sign_in_on()
    {
        var route = ARouteIn();
        _host.SignedIn();

        var failed = await Assert.ThrowsAsync<ActionFailedException>(() => _host.SendAsync(new SignOutRoute(route.Id)));

        Assert.Equal(ErrorCodes.ProtectionSignInOff, failed.Code);
    }

    [Fact]
    public async Task A_route_created_after_an_upgrade_enforces()
    {
        var project = _host.AProjectIn();
        _host.SignedIn();
        _host.Seed(new ClusterProtectionSaved(ClusterProtection.Upgraded with { Upgrade = new ProtectionUpgrade(_host.Time.GetUtcNow(), "1.0.0") }));

        var id = await _host.SendAsync(new CreateRoute(project.Id, "new.example.com", "/", [new("web", 80, 100)]));

        Assert.Equal(ProtectionMode.Enforce, _host.State.Routes[id].Protection!.Mode);
    }

    [Fact]
    public async Task The_cluster_view_lists_every_route_with_its_effective_level()
    {
        var route = ARouteIn();
        _host.SignedIn(Role.Viewer);
        _host.Seed(new ClusterProtectionSaved(ClusterProtection.NewCluster));

        var view = await _host.QueryAsync(new GetProtection());

        Assert.Equal(ProtectionLevel.Standard, view.Level);
        var summary = Assert.Single(view.Routes);
        Assert.Equal((route.Id, AppliedLevel.Standard, ProtectionSource.Cluster), (summary.RouteId, summary.Level, summary.LevelSource));
    }

    [Fact]
    public void Stats_count_what_was_blocked_and_what_only_would_have_been()
    {
        var routeId = Guid.NewGuid();
        var now = DateTimeOffset.UnixEpoch;
        SecurityEventView Event(string outcome, string address, long count) =>
            new("ap-1", now, now, outcome, "files", routeId, address, null, count, new VisitorSupplied("GET", "/.env", null));

        var stats = ProtectionStats.Of([Event("blocked", "203.0.113.1", 3), Event("wouldBlock", "203.0.113.2", 5), Event("allowed", "203.0.113.3", 7)], bans: 2);

        Assert.Equal((3, 5, 2, 2), (stats.Blocked, stats.WouldBlock, stats.Addresses, stats.Bans));
        Assert.Equal(5, stats.WouldBlockByRoute[routeId]);
        Assert.Equal(15, stats.MatchesByReason["files"]);
    }

    [Fact]
    public async Task A_route_s_view_says_which_extras_need_setting_up_first()
    {
        var route = ARouteIn();
        _host.SignedIn(Role.Viewer);

        var view = await _host.QueryAsync(new GetRouteProtection(route.Id));

        Assert.Equal((false, false, false), (view.HasCountryFile, view.HasSingleSignOn, view.HasDatacenterList));
    }
}
