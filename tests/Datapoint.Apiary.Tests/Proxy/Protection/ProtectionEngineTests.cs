using System.Globalization;
using System.Net;
using Datapoint.Apiary.Cluster.Protection;
using Datapoint.Apiary.Proxy.Protection;
using Datapoint.Apiary.Proxy.Protection.Countries;
using Datapoint.Apiary.Testing;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging.Abstractions;

namespace Datapoint.Apiary.Tests.Proxy.Protection;

public sealed class ProtectionEngineTests
{
    private static readonly ProtectionRule s_rule = new(Guid.NewGuid(), "Export", null, null, RulePathMode.Prefix, "/export", null, null, RuleAction.Block, Monitor: false, null, TestClock.Now, null);

    [Theory]
    [InlineData("GET", "/export/all", true)]
    [InlineData("GET", "/EXPORT", true)]
    [InlineData("GET", "/other", false)]
    public void A_prefix_rule_matches_the_start_of_the_path(string method, string path, bool matches) =>
        Assert.Equal(matches, RulePlan.Compile(s_rule)!.Matches(method, path, _ => null));

    [Theory]
    [InlineData("/api/v1/export", true)]
    [InlineData("/api/v3/export", false)]
    public void A_regex_rule_matches_its_pattern(string path, bool matches) =>
        Assert.Equal(matches, RulePlan.Compile(s_rule with { PathMode = RulePathMode.Regex, Path = "^/api/v[12]/export" })!.Matches("GET", path, _ => null));

    [Fact]
    public void A_rule_whose_pattern_can_t_be_read_is_left_out() =>
        Assert.Null(RulePlan.Compile(s_rule with { PathMode = RulePathMode.Regex, Path = "([" }));

    [Theory]
    [InlineData("post", "text/XML", true)]
    [InlineData("GET", "text/xml", false)]
    [InlineData("POST", "text/plain", false)]
    [InlineData("POST", null, false)]
    public void A_rule_can_ask_for_a_method_and_a_header(string method, string? contentType, bool matches)
    {
        var plan = RulePlan.Compile(s_rule with { Method = "POST", Header = "Content-Type", HeaderValue = "xml" })!;

        Assert.Equal(matches, plan.Matches(method, "/export", _ => contentType));
    }

    [Fact]
    public async Task Bans_are_enforced_here_until_every_replica_has_them()
    {
        using var cluster = new FakeClusterState { IsWritable = false };
        var pending = new PendingBans();
        using var maintenance = Maintenance(cluster, pending);
        pending.Add(ABan());

        await maintenance.WriteBansAsync(TestContext.Current.CancellationToken);
        var whilePaused = (pending.Contains("203.0.113.7"), pending.Pending.Contains(IPAddress.Parse("203.0.113.7")));
        cluster.IsWritable = true;
        await maintenance.WriteBansAsync(TestContext.Current.CancellationToken);

        Assert.Equal((true, true), whilePaused);
        Assert.Equal((0, null), (pending.Count, pending.Find("203.0.113.7")));
        Assert.True(cluster.Current.Bans.ContainsKey("203.0.113.7"));
    }

    [Fact]
    public void A_ban_made_longer_while_the_first_was_shared_is_kept()
    {
        var pending = new PendingBans();
        pending.Add(ABan());
        var batch = pending.Batch();
        pending.Add(ABan() with { Strikes = 2 });

        pending.Written(batch);

        Assert.Equal(2, pending.Find("203.0.113.7")!.Strikes);
    }

    [Fact]
    public void Under_attack_on_one_replica_starts_and_ends()
    {
        var local = new LocalUnderAttack();
        var attack = new UnderAttack(TestClock.Now, TestClock.Now.AddHours(1), null);

        local.Start(attack);
        var started = (local.Current, local.Version);
        local.End();

        Assert.Equal((attack, 1), started);
        Assert.Equal((null, 2), (local.Current, local.Version));
    }

    [Fact]
    public void Hardening_adds_what_the_app_left_out()
    {
        var context = AResponse();
        context.Response.Headers.Append("X-Powered-By", "PHP/5.4");
        context.Response.Headers.Append("Set-Cookie", "id=1");

        ResponseHardening.Harden(context, APlan(Checks.Fingerprints | Checks.Headers | Checks.Frames | Checks.CrossOrigin | Checks.Cookies));

        var headers = context.Response.Headers;
        Assert.False(headers.ContainsKey("X-Powered-By"));
        Assert.Equal(("nosniff", "frame-ancestors 'self'"), (headers["X-Content-Type-Options"].ToString(), headers.ContentSecurityPolicy.ToString()));
        Assert.Equal(("same-origin-allow-popups", "id=1; Secure; SameSite=Lax"), (headers["Cross-Origin-Opener-Policy"].ToString(), headers.SetCookie.ToString()));
    }

    [Theory]
    [InlineData("X-Frame-Options", "DENY", "")]
    [InlineData("Content-Security-Policy", "frame-ancestors 'none'", "frame-ancestors 'none'")]
    public void Hardening_keeps_the_app_s_own_rule_about_frames(string header, string value, string policy)
    {
        var context = AResponse();
        context.Response.Headers.Append(header, value);

        ResponseHardening.Harden(context, APlan(Checks.Frames));

        Assert.Equal(policy, context.Response.Headers.ContentSecurityPolicy.ToString());
    }

    [Theory]
    [InlineData(true, "Content-Security-Policy-Report-Only")]
    [InlineData(false, "Content-Security-Policy")]
    public void A_route_s_policy_is_enforced_or_only_reports(bool reportOnly, string header)
    {
        var context = AResponse();

        ResponseHardening.Harden(context, APlan(Checks.None, new RouteExtras { ContentSecurityPolicy = new ContentSecurityPolicy("default-src 'self'", reportOnly) }));

        Assert.Equal("default-src 'self'", context.Response.Headers[header].ToString());
    }

    [Theory]
    [InlineData("425054", "PT")]
    [InlineData("A20100", 256L)]
    [InlineData("C2FFFF", 65535L)]
    [InlineData("0101FF", 255L)]
    [InlineData("683FF0000000000000", 1.0)]
    [InlineData("04083F800000", 1.0)]
    [InlineData("0107", true)]
    [InlineData("0007", false)]
    public void Country_file_values_are_read(string hex, object expected) =>
        Assert.Equal(expected, new MaxMindDecoder(Convert.FromHexString(hex), 0).Decode(0, out _));

    [Fact]
    public void Country_file_lists_and_pointers_are_read()
    {
        var list = new MaxMindDecoder(Convert.FromHexString("0204425054424553"), 0).Decode(0, out _);
        var pointed = new MaxMindDecoder(Convert.FromHexString("2002425054"), 0).Decode(0, out var next);

        Assert.Equal(["PT", "ES"], Assert.IsType<List<object?>>(list));
        Assert.Equal(("PT", 2), (pointed, next));
    }

    [Theory]
    [InlineData("2000")]
    [InlineData("E1A101A101")]
    [InlineData("FF000000")]
    [InlineData("425")]
    public void A_country_file_that_loops_or_lies_about_its_sizes_is_refused(string hex) =>
        Assert.Throws<InvalidDataException>(() => new MaxMindDecoder(Convert.FromHexString(hex.PadRight(hex.Length + (hex.Length % 2), '0')), 0).Decode(0, out _));

    [Fact]
    public void Long_text_in_a_country_file_is_read()
    {
        var text = new string('a', 300);
        var size = (text.Length - 285).ToString("X4", CultureInfo.InvariantCulture);

        Assert.Equal(text, new MaxMindDecoder([.. Convert.FromHexString("5E" + size), .. System.Text.Encoding.ASCII.GetBytes(text)], 0).Decode(0, out _));
    }

    private static Ban ABan() => new("203.0.113.7", ProtectionCatalog.Scanners, null, 1, TestClock.Now, TestClock.Now.AddMinutes(15));

    private static ProtectionMaintenance Maintenance(FakeClusterState cluster, PendingBans pending)
    {
        var clock = TestClock.Fake();
        return new(cluster, pending, new ProtectionEvents(clock, NullLogger<ProtectionEvents>.Instance), clock, NullLogger<ProtectionMaintenance>.Instance);
    }

    private static DefaultHttpContext AResponse()
    {
        var context = new DefaultHttpContext();
        context.Request.Scheme = "https";
        return context;
    }

    private static RoutePlan APlan(Checks on, RouteExtras? extras = null) => new()
    {
        RouteId = Guid.NewGuid(),
        Level = AppliedLevel.Strict,
        Monitor = false,
        On = on,
        Exemptions = [],
        Rules = [],
        Extras = extras ?? RouteExtras.None,
        Scope = "route",
    };
}
