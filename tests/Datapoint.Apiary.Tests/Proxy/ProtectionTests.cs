using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Datapoint.Apiary.Cluster.Protection;
using Datapoint.Apiary.Cluster.Routes;
using Datapoint.Apiary.Proxy.Protection;
using Datapoint.Apiary.Tests.Hosting;
using static Datapoint.Apiary.Testing.Builders.StateBuilders;

namespace Datapoint.Apiary.Tests.Proxy;

public sealed partial class ProtectionTests : IAsyncLifetime
{
    private const string Browser = "Mozilla/5.0 (Macintosh; Intel Mac OS X 14_0) AppleWebKit/605.1.15 Safari/605.1.15";
    private static readonly ClusterProtection s_enforcing = ClusterProtection.NewCluster with { ChallengeKey = Convert.ToBase64String(new byte[32]) };
    private ApiaryApp _app = null!;
    private Backend _web = null!;
    private HttpClient _client = null!;

    public async ValueTask InitializeAsync()
    {
        _app = await ApiaryApp.StartAsync();
        _web = await Backend.StartAsync("web");
        _client = Clients.Public(_app);
    }

    public async ValueTask DisposeAsync()
    {
        _client.Dispose();
        await _web.DisposeAsync();
        await _app.DisposeAsync();
    }

    [Fact]
    public async Task A_leaked_file_gets_a_404_without_reaching_the_target()
    {
        await _app.SeedAsync(new ClusterProtectionSaved(s_enforcing), new RouteSaved(RouteTo(_web)));

        using var response = await GetAsync("/.env");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task An_attack_tool_gets_a_403_with_a_reference()
    {
        await _app.SeedAsync(new ClusterProtectionSaved(s_enforcing), new RouteSaved(RouteTo(_web)));

        using var response = await GetAsync("/", ("User-Agent", "sqlmap/1.7"));

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Matches(ReferencePattern(), response.Headers.GetValues("X-Apiary-Reference").Single());
    }

    [Fact]
    public async Task A_browser_that_is_blocked_sees_the_reference_on_the_page()
    {
        await _app.SeedAsync(new ClusterProtectionSaved(s_enforcing), new RouteSaved(RouteTo(_web)));

        using var response = await GetAsync("/?q=${jndi:ldap://x}", ("User-Agent", Browser), ("Accept", "text/html"));
        var page = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Matches(ReferencePattern(), ReferenceOnPage().Match(page).Groups["value"].Value);
    }

    [Fact]
    public async Task Monitor_mode_lets_the_request_through()
    {
        await _app.SeedAsync(new ClusterProtectionSaved(ClusterProtection.Upgraded), new RouteSaved(RouteTo(_web)));

        using var response = await GetAsync("/", ("User-Agent", "sqlmap/1.7"));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task A_route_set_to_off_lets_attack_tools_through()
    {
        var route = RouteTo(_web);
        await _app.SeedAsync(new ClusterProtectionSaved(s_enforcing), new RouteSaved(route), new RouteProtectionSaved(route.Id, new RouteProtection { Level = ProtectionLevel.Off }));

        using var response = await GetAsync("/", ("User-Agent", "sqlmap/1.7"));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task An_exception_lets_one_path_skip_one_protection()
    {
        var route = RouteTo(_web);
        var exemption = new ProtectionExemption(Guid.NewGuid(), ExceptionKind.Path, "/scan", null, ProtectionCatalog.Tools, "Our scanner", DateTimeOffset.UtcNow, null);
        await _app.SeedAsync(new ClusterProtectionSaved(s_enforcing), new RouteSaved(route), new RouteProtectionSaved(route.Id, new RouteProtection { Exceptions = [exemption] }));

        using var allowed = await GetAsync("/scan/report", ("User-Agent", "nikto"));
        using var blocked = await GetAsync("/other", ("User-Agent", "nikto"));

        Assert.Equal((HttpStatusCode.OK, HttpStatusCode.Forbidden), (allowed.StatusCode, blocked.StatusCode));
    }

    [Fact]
    public async Task A_denied_address_is_refused_on_every_route_even_when_off()
    {
        var route = RouteTo(_web);
        await _app.SeedAsync(
            new ClusterProtectionSaved(s_enforcing),
            new RouteSaved(route),
            new RouteProtectionSaved(route.Id, new RouteProtection { Level = ProtectionLevel.Off }),
            new DenyEntrySaved(new DenyEntry(Guid.NewGuid(), "127.0.0.0/8", "Test", DateTimeOffset.UtcNow, null, null)));

        using var response = await GetAsync("/");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task A_banned_address_gets_the_page_without_the_brand()
    {
        var ban = new Ban("127.0.0.1", Ban.Manual, null, 1, DateTimeOffset.UtcNow, DateTimeOffset.UtcNow.AddHours(1));
        await _app.SeedAsync(new ClusterProtectionSaved(s_enforcing), new RouteSaved(RouteTo(_web)), new BansAdded([ban]));

        using var response = await GetAsync("/", ("Accept", "text/html"));
        var page = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Contains("Your network is blocked for a while", page, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_path_with_an_encoded_slash_is_refused_before_routing()
    {
        await _app.SeedAsync(new ClusterProtectionSaved(s_enforcing), new RouteSaved(RouteTo(_web)));

        using var response = await GetAsync("/files/%2Fetc%2Fpasswd");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Responses_lose_server_details_and_gain_safe_headers()
    {
        await _app.SeedAsync(new ClusterProtectionSaved(s_enforcing), new RouteSaved(RouteTo(_web)));

        using var response = await GetAsync("/");

        Assert.False(response.Headers.Contains("Server"));
        Assert.Equal(("nosniff", "strict-origin-when-cross-origin"), (Header(response, "X-Content-Type-Options"), Header(response, "Referrer-Policy")));
    }

    [Fact]
    public async Task Under_attack_a_browser_solves_the_challenge_once()
    {
        var attack = new UnderAttack(DateTimeOffset.UtcNow, DateTimeOffset.UtcNow.AddHours(1), null);
        await _app.SeedAsync(new ClusterProtectionSaved(s_enforcing with { Attack = attack }), new RouteSaved(RouteTo(_web)));

        using var challenge = await GetAsync("/cart", ("User-Agent", Browser), ("Accept", "text/html"));
        var page = await challenge.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        var token = TokenOnPage().Match(page).Groups["value"].Value;
        using var answer = await PostAsync($"/cart?{ChallengeTokens.Marker}", ("token", token), ("answer", Solve(token)), ("return", "/cart"));
        var cookie = answer.Headers.GetValues("Set-Cookie").Single().Split(';')[0];
        using var passed = await GetAsync("/cart", ("User-Agent", Browser), ("Accept", "text/html"), ("Cookie", cookie));

        Assert.Equal((HttpStatusCode.Forbidden, HttpStatusCode.SeeOther, "/cart", HttpStatusCode.OK), (challenge.StatusCode, answer.StatusCode, answer.Headers.Location?.ToString(), passed.StatusCode));
        Assert.Contains("script-src 'sha256-", Header(challenge, "Content-Security-Policy"), StringComparison.Ordinal);
        Assert.DoesNotContain("apiary-pass", await passed.Content.ReadAsStringAsync(TestContext.Current.CancellationToken), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Under_attack_api_calls_arent_challenged()
    {
        var attack = new UnderAttack(DateTimeOffset.UtcNow, DateTimeOffset.UtcNow.AddHours(1), null);
        await _app.SeedAsync(new ClusterProtectionSaved(s_enforcing with { Attack = attack }), new RouteSaved(RouteTo(_web)));

        using var response = await GetAsync("/api/items", ("User-Agent", Browser), ("Accept", "application/json"));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Theory]
    [InlineData(RuleAction.Block, false, HttpStatusCode.Forbidden)]
    [InlineData(RuleAction.Block, true, HttpStatusCode.OK)]
    [InlineData(RuleAction.Challenge, false, HttpStatusCode.Forbidden)]
    public async Task A_rule_acts_on_what_it_matches_unless_it_only_logs(RuleAction action, bool monitor, HttpStatusCode expected)
    {
        await _app.SeedAsync(new ClusterProtectionSaved(s_enforcing), new RouteSaved(RouteTo(_web)), new ProtectionRuleSaved(ARule(action, monitor)));

        using var matched = await GetAsync("/export/all", ("User-Agent", Browser), ("Accept", "text/html"));
        using var other = await GetAsync("/", ("User-Agent", Browser), ("Accept", "text/html"));

        Assert.Equal((expected, HttpStatusCode.OK), (matched.StatusCode, other.StatusCode));
    }

    [Fact]
    public async Task A_rule_that_bans_blocks_the_address_everywhere()
    {
        await _app.SeedAsync(new ClusterProtectionSaved(s_enforcing), new RouteSaved(RouteTo(_web)), new ProtectionRuleSaved(ARule(RuleAction.Ban, monitor: false)));

        using var matched = await GetAsync("/export");
        using var after = await GetAsync("/");

        Assert.Equal((HttpStatusCode.Forbidden, HttpStatusCode.Forbidden), (matched.StatusCode, after.StatusCode));
    }

    [Fact]
    public async Task An_exception_lets_one_path_skip_a_rule()
    {
        var route = RouteTo(_web);
        var rule = ARule(RuleAction.Block, monitor: false);
        var exemption = new ProtectionExemption(Guid.NewGuid(), ExceptionKind.Path, "/export/public", null, ProtectionExemption.RulePrefix + rule.Id, "Public export", DateTimeOffset.UtcNow, null);
        await _app.SeedAsync(
            new ClusterProtectionSaved(s_enforcing),
            new RouteSaved(route),
            new ProtectionRuleSaved(rule),
            new RouteProtectionSaved(route.Id, new RouteProtection { Exceptions = [exemption] }));

        using var allowed = await GetAsync("/export/public");
        using var blocked = await GetAsync("/export/private");

        Assert.Equal((HttpStatusCode.OK, HttpStatusCode.Forbidden), (allowed.StatusCode, blocked.StatusCode));
    }

    private static ProtectionRule ARule(RuleAction action, bool monitor) =>
        new(Guid.NewGuid(), "Export", null, null, RulePathMode.Prefix, "/export", null, null, action, monitor, null, DateTimeOffset.UtcNow, null);

    private static Route RouteTo(Backend backend) =>
        ARoute(host: "shop.example.com") with { Targets = [new RouteTarget(backend.Address.ToString(), backend.Port, 100)] };

    private static string Header(HttpResponseMessage response, string name) =>
        response.Headers.TryGetValues(name, out var values) || response.Content.Headers.TryGetValues(name, out values) ? string.Join(", ", values) : "";

    private static string Solve(string token)
    {
        for (var answer = 0; ; answer++)
        {
            if (ChallengeTokens.LeadingZeroBits(SHA256.HashData(Encoding.ASCII.GetBytes($"{token}:{answer}"))) >= ChallengeTokens.Difficulty)
            {
                return answer.ToString(System.Globalization.CultureInfo.InvariantCulture);
            }
        }
    }

    private async Task<HttpResponseMessage> GetAsync(string path, params (string Name, string Value)[] headers)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, $"http://shop.example.com{path}");
        foreach (var (name, value) in headers)
        {
            request.Headers.TryAddWithoutValidation(name, value);
        }

        return await _client.SendAsync(request, TestContext.Current.CancellationToken);
    }

    private async Task<HttpResponseMessage> PostAsync(string path, params (string Name, string Value)[] fields)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, $"http://shop.example.com{path}")
        {
            Content = new FormUrlEncodedContent(fields.Select(f => KeyValuePair.Create(f.Name, f.Value))),
        };
        request.Headers.TryAddWithoutValidation("User-Agent", Browser);
        return await _client.SendAsync(request, TestContext.Current.CancellationToken);
    }

    [GeneratedRegex("^ap-[0-9a-f]{5}$", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex ReferencePattern();

    [GeneratedRegex("class=\"data\"[^>]*>(?<value>ap-[0-9a-f]{5})<", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex ReferenceOnPage();

    [GeneratedRegex("name=\"token\" value=\"(?<value>[^\"]+)\"", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex TokenOnPage();
}
