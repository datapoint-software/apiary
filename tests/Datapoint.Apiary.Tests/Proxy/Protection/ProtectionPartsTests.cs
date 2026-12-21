using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Datapoint.Apiary.Cluster.Protection;
using Datapoint.Apiary.Cluster.State;
using Datapoint.Apiary.Proxy.Protection;
using Datapoint.Apiary.Testing;
using Datapoint.Apiary.Tests.Hosting;
using Microsoft.Extensions.Logging.Abstractions;

namespace Datapoint.Apiary.Tests.Proxy.Protection;

public sealed partial class ProtectionPartsTests
{
    private static readonly IPAddress s_visitor = IPAddress.Parse("203.0.113.7");

    [Fact]
    public void Bans_for_the_same_network_within_a_day_last_longer()
    {
        var first = Banning.Next(null, "203.0.113.7", ProtectionCatalog.Scanners, null, TestClock.Now);
        var second = Banning.Next(first, "203.0.113.7", ProtectionCatalog.Scanners, null, first.Until);
        var third = Banning.Next(second, "203.0.113.7", ProtectionCatalog.Scanners, null, second.Until);
        var fourth = Banning.Next(third, "203.0.113.7", ProtectionCatalog.Scanners, null, third.Until);

        Assert.Equal(
            [TimeSpan.FromMinutes(15), TimeSpan.FromHours(1), TimeSpan.FromHours(24), TimeSpan.FromHours(24)],
            [first.Until - first.At, second.Until - second.At, third.Until - third.At, fourth.Until - fourth.At]);
    }

    [Fact]
    public void A_ban_more_than_a_day_after_the_last_starts_over()
    {
        var old = Banning.Next(null, "203.0.113.7", ProtectionCatalog.Scanners, null, TestClock.Now) with { Strikes = 3 };

        Assert.Equal(1, Banning.Next(old, "203.0.113.7", ProtectionCatalog.Scanners, null, old.Until.AddDays(2)).Strikes);
    }

    [Theory]
    [InlineData("203.0.113.7", "203.0.113.7", "203.0.113.0/24")]
    [InlineData("2001:db8::1:2:3:4", "2001:db8::/64", "2001:db8::/64")]
    [InlineData("::ffff:203.0.113.7", "203.0.113.7", "203.0.113.0/24")]
    public void Bans_cover_an_address_or_its_network(string address, string own, string wide) =>
        Assert.Equal((own, wide), (BanNetworks.Of(IPAddress.Parse(address)), BanNetworks.Wide(IPAddress.Parse(address))));

    [Fact]
    public void A_solved_challenge_passes()
    {
        var (tokens, _) = Challenges();
        var token = tokens.Issue("shop.example.com", s_visitor);

        Assert.Equal(ChallengeAnswer.Passed, tokens.Check(token, Solve(token), "shop.example.com", s_visitor));
    }

    [Fact]
    public void A_challenge_without_an_answer_passes_only_after_a_wait()
    {
        var (tokens, clock) = Challenges();
        var token = tokens.Issue("shop.example.com", s_visitor);
        var early = tokens.Check(token, "", "shop.example.com", s_visitor);
        clock.Advance(ChallengeTokens.Wait);

        Assert.Equal((ChallengeAnswer.TooSoon, ChallengeAnswer.Passed), (early, tokens.Check(token, "", "shop.example.com", s_visitor)));
    }

    [Fact]
    public void A_challenge_from_another_host_or_network_fails()
    {
        var (tokens, _) = Challenges();
        var token = tokens.Issue("shop.example.com", s_visitor);

        Assert.Equal(
            (ChallengeAnswer.Invalid, ChallengeAnswer.Invalid),
            (tokens.Check(token, Solve(token), "other.example.com", s_visitor), tokens.Check(token, Solve(token), "shop.example.com", IPAddress.Parse("198.51.100.1"))));
    }

    [Fact]
    public void A_pass_lasts_a_day_for_its_host_and_network()
    {
        var (tokens, clock) = Challenges();
        var pass = tokens.Pass("shop.example.com", s_visitor);
        var sameNetwork = tokens.HasPass(pass, "shop.example.com", IPAddress.Parse("203.0.113.99"));
        var otherHost = tokens.HasPass(pass, "other.example.com", s_visitor);
        clock.Advance(ChallengeTokens.PassLifetime);

        Assert.Equal((true, false, false), (sameNetwork, otherHost, tokens.HasPass(pass, "shop.example.com", s_visitor)));
    }

    [Theory]
    [InlineData("/cart?id=1", "/cart?id=1")]
    [InlineData("//evil.example/", "/")]
    [InlineData("https://evil.example/", "/")]
    [InlineData("/\\evil.example", "/")]
    public void A_challenge_only_returns_to_this_site(string target, string expected) =>
        Assert.Equal(expected, ChallengeResponse.SafeReturn(target, "/"));

    [Theory]
    [InlineData("id=1; Path=/", true, "id=1; Path=/; Secure; SameSite=Lax")]
    [InlineData("id=1; Path=/", false, "id=1; Path=/; SameSite=Lax")]
    [InlineData("id=1; secure; SameSite=None", true, "id=1; secure; SameSite=None")]
    public void Cookies_get_the_flags_they_lack(string cookie, bool https, string expected) =>
        Assert.Equal(expected, ResponseHardening.HardenedCookie(cookie, https));

    [Fact]
    public void Events_from_one_address_for_one_reason_group_by_minute()
    {
        var events = new ProtectionEvents(TestClock.Fake(), NullLogger<ProtectionEvents>.Instance);
        var first = events.Record(ProtectionOutcome.Blocked, ProtectionCatalog.Tools, null, s_visitor, "GET", "/", "sqlmap");
        var second = events.Record(ProtectionOutcome.Blocked, ProtectionCatalog.Tools, null, s_visitor, "GET", "/admin", "sqlmap");

        var group = Assert.Single(events.Snapshot());

        Assert.Equal((first, 2L, "/"), (second, group.Count, group.Path));
        Assert.Matches(ReferencePattern(), first);
    }

    [Fact]
    public void Events_older_than_a_day_are_pruned()
    {
        var clock = TestClock.Fake();
        var events = new ProtectionEvents(clock, NullLogger<ProtectionEvents>.Instance);
        events.Record(ProtectionOutcome.Blocked, ProtectionCatalog.Tools, null, s_visitor, "GET", "/", null);
        clock.Advance(ProtectionEvents.Kept + TimeSpan.FromMinutes(2));

        events.Prune();

        Assert.Empty(events.Snapshot());
    }

    [Fact]
    public async Task A_tls_fingerprint_describes_the_client_hello()
    {
        var record = await TlsClientHello.CaptureAsync("shop.example.com");

        var fingerprint = Ja4.Of(record.AsSpan(5));

        Assert.Matches(Ja4Pattern(), fingerprint);
        Assert.Equal(fingerprint, Ja4.Of(record.AsSpan(5)));
    }

    [Fact]
    public void A_record_that_isnt_a_client_hello_has_no_fingerprint() =>
        Assert.Null(Ja4.Of([2, 0, 0, 0]));

    [Fact]
    public async Task A_search_bot_from_its_own_host_is_genuine()
    {
        var verifier = new SearchBotVerifier((_, _) => Task.FromResult<string?>("crawl-1.googlebot.com"), (_, _) => Task.FromResult(new[] { s_visitor }));
        var google = Signatures.ClaimedSearchBot("Googlebot/2.1");
        var first = verifier.IsGenuine(s_visitor, google);

        await verifier.CheckAsync(s_visitor, google);

        Assert.Equal((null, true), (first, verifier.IsGenuine(s_visitor, google)));
    }

    [Fact]
    public async Task A_search_bot_whose_host_doesnt_point_back_is_fake()
    {
        var verifier = new SearchBotVerifier((_, _) => Task.FromResult<string?>("crawl-1.googlebot.com"), (_, _) => Task.FromResult(new[] { IPAddress.Parse("66.249.66.1") }));
        var google = Signatures.ClaimedSearchBot("Googlebot/2.1");

        await verifier.CheckAsync(s_visitor, google);

        Assert.False(verifier.IsGenuine(s_visitor, google));
    }

    private static (ChallengeTokens Tokens, Microsoft.Extensions.Time.Testing.FakeTimeProvider Clock) Challenges()
    {
        var clock = TestClock.Fake();
        var cluster = new FakeClusterState { Current = ApiaryState.Empty with { Protection = ClusterProtection.NewCluster with { ChallengeKey = Convert.ToBase64String(new byte[32]) } } };
        return (new ChallengeTokens(cluster, clock), clock);
    }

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

    [GeneratedRegex("^ap-[0-9a-f]{5}$", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex ReferencePattern();

    [GeneratedRegex("^t1[0-3][di][0-9]{4}[0-9a-z]{2}_[0-9a-f]{12}_[0-9a-f]{12}$", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex Ja4Pattern();
}
