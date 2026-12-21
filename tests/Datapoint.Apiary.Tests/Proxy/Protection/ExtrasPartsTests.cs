using System.Net;
using System.Text;
using Datapoint.Apiary.Cluster.Protection;
using Datapoint.Apiary.Proxy.Protection;
using Datapoint.Apiary.Proxy.Protection.Countries;
using Datapoint.Apiary.Proxy.Protection.SignIn;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Time.Testing;

namespace Datapoint.Apiary.Tests.Proxy.Protection;

public sealed class ExtrasPartsTests
{
    private static readonly SignInGate s_gate = new([], SendIdentity: true, Convert.ToBase64String(new byte[32]));
    private static readonly Guid s_route = Guid.CreateVersion7();

    [Theory]
    [InlineData(24)]
    [InlineData(28)]
    [InlineData(32)]
    public void A_country_file_finds_the_country_of_an_address(int recordSize)
    {
        var database = MaxMindDatabase.Open(MaxMindWriter.Countries(recordSize, ("203.0.113.0/24", "PT"), ("198.51.100.0/25", "ES"), ("2001:db8::/32", "FR")));

        Assert.Equal("PT", database.CountryOf(IPAddress.Parse("203.0.113.9")));
        Assert.Equal("ES", database.CountryOf(IPAddress.Parse("198.51.100.1")));
        Assert.Equal("FR", database.CountryOf(IPAddress.Parse("2001:db8::1")));
        Assert.Equal("PT", database.CountryOf(IPAddress.Parse("::ffff:203.0.113.9")));
        Assert.Null(database.CountryOf(IPAddress.Parse("198.51.100.200")));
        Assert.Null(database.CountryOf(IPAddress.Parse("192.0.2.1")));
    }

    [Fact]
    public void A_file_that_isn_t_a_country_file_is_refused()
    {
        Assert.Throws<InvalidDataException>(() => MaxMindDatabase.Open(Encoding.UTF8.GetBytes("not a database")));
    }

    [Fact]
    public void A_country_file_that_ends_too_soon_is_refused()
    {
        var bytes = MaxMindWriter.Countries(24, ("203.0.113.0/24", "PT"));

        Assert.Throws<InvalidDataException>(() => MaxMindDatabase.Open([.. bytes.AsSpan(0, bytes.Length - 3)]));
    }

    [Theory]
    [InlineData("application/json", true)]
    [InlineData("application/json; charset=utf-8", true)]
    [InlineData("application/problem+json", true)]
    [InlineData("text/plain", false)]
    [InlineData(null, false)]
    public void Only_json_bodies_are_checked(string? contentType, bool json)
    {
        Assert.Equal(json, JsonBodies.IsJson(contentType));
    }

    [Theory]
    [InlineData("""{"a":{"b":1}}""", 2, false)]
    [InlineData("""{"a":{"b":[1]}}""", 2, true)]
    [InlineData("[[[[]]]]", 3, true)]
    [InlineData("""{"a": [1, 2, 3}""", 1, true)]
    [InlineData("""{"a": [1, 2, 3}""", 5, false)]
    public void Json_deeper_than_the_limit_is_found(string json, int depth, bool tooDeep)
    {
        Assert.Equal(tooDeep, JsonBodies.TooDeep(Encoding.UTF8.GetBytes(json), depth));
    }

    [Fact]
    public async Task A_json_body_over_the_size_is_refused_without_reading_it_all()
    {
        var context = new DefaultHttpContext();
        context.Request.ContentType = "application/json";
        context.Request.Body = new MemoryStream(Encoding.UTF8.GetBytes("[" + new string(' ', 3000) + "]"));

        Assert.Equal(StatusCodes.Status413PayloadTooLarge, await JsonBodies.CheckAsync(context.Request, new JsonLimits(8, 2), TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task A_json_body_within_the_limits_reaches_the_app_unchanged()
    {
        var context = new DefaultHttpContext();
        context.Request.ContentType = "application/json";
        context.Request.Body = new MemoryStream(Encoding.UTF8.GetBytes("""{"name":"Rita"}"""));

        Assert.Equal(StatusCodes.Status200OK, await JsonBodies.CheckAsync(context.Request, new JsonLimits(8, 2), TestContext.Current.CancellationToken));
        Assert.Equal("""{"name":"Rita"}""", await new StreamReader(context.Request.Body).ReadToEndAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public void A_sign_in_cookie_reads_back_on_its_route_and_host()
    {
        var now = DateTimeOffset.UtcNow;
        var cookie = RouteSignInCookie.Create(s_gate, Identity(now.AddHours(1)));

        Assert.Equal("rita@example.com", RouteSignInCookie.Read(s_gate, s_route, "SHOP.example.com", cookie, now)?.Email);
        Assert.Null(RouteSignInCookie.Read(s_gate, s_route, "other.example.com", cookie, now));
        Assert.Null(RouteSignInCookie.Read(s_gate, Guid.CreateVersion7(), "shop.example.com", cookie, now));
        Assert.Null(RouteSignInCookie.Read(s_gate, s_route, "shop.example.com", cookie, now.AddHours(2)));
    }

    [Fact]
    public void A_changed_or_foreign_sign_in_cookie_is_refused()
    {
        var now = DateTimeOffset.UtcNow;
        var cookie = RouteSignInCookie.Create(s_gate, Identity(now.AddHours(1)));
        var otherKey = s_gate with { CookieKey = Convert.ToBase64String(Enumerable.Repeat((byte)1, 32).ToArray()) };

        Assert.Null(RouteSignInCookie.Read(otherKey, s_route, "shop.example.com", cookie, now));
        Assert.Null(RouteSignInCookie.Read(s_gate, s_route, "shop.example.com", "x" + cookie, now));
        Assert.Null(RouteSignInCookie.Read(s_gate, s_route, "shop.example.com", "garbage", now));
    }

    [Fact]
    public void A_sign_in_stops_working_when_its_group_is_no_longer_allowed()
    {
        var now = DateTimeOffset.UtcNow;
        var cookie = RouteSignInCookie.Create(s_gate, Identity(now.AddHours(1)));

        Assert.Null(RouteSignInCookie.Read(s_gate with { Groups = ["finance"] }, s_route, "shop.example.com", cookie, now));
        Assert.NotNull(RouteSignInCookie.Read(s_gate with { Groups = ["STAFF"] }, s_route, "shop.example.com", cookie, now));
    }

    [Fact]
    public void Only_the_allowed_groups_are_kept_in_the_cookie()
    {
        Assert.Equal(["staff"], RouteSignInCookie.Kept(s_gate with { Groups = ["staff"] }, ["admins", "staff"]));
        Assert.Equal(RouteSignInCookie.MaximumGroups, RouteSignInCookie.Kept(s_gate, [.. Enumerable.Range(0, 50).Select(i => $"g{i}")]).Count);
    }

    [Theory]
    [InlineData("rita@example.com", "rita@example.com")]
    [InlineData("João Lopes", "Jo%C3%A3o Lopes")]
    [InlineData("a,b%c", "a%2Cb%25c")]
    [InlineData("line\r\nbreak", "line%0D%0Abreak")]
    public void Identity_headers_keep_plain_text_and_encode_the_rest(string text, string header)
    {
        Assert.Equal(header, IdentityHeaders.Encode(text));
    }

    [Fact]
    public void Identity_headers_sent_by_the_visitor_are_removed()
    {
        var headers = new HeaderDictionary { [IdentityHeaders.Email] = "ceo@example.com", [IdentityHeaders.Groups] = "admins", ["Accept"] = "*/*" };

        IdentityHeaders.Strip(headers);

        Assert.Equal(["Accept"], headers.Keys);
    }

    [Theory]
    [InlineData("10.1.2.3", true)]
    [InlineData("172.20.0.1", true)]
    [InlineData("192.168.1.1", true)]
    [InlineData("127.0.0.1", true)]
    [InlineData("::ffff:10.0.0.1", true)]
    [InlineData("fd00::1", true)]
    [InlineData("203.0.113.9", false)]
    [InlineData("2001:db8::1", false)]
    public void Private_addresses_are_told_apart(string address, bool isPrivate)
    {
        Assert.Equal(isPrivate, RouteExtrasGate.IsPrivate(IPAddress.Parse(address)));
    }

    [Fact]
    public void A_client_certificate_from_the_route_s_authority_is_accepted()
    {
        using var authority = new DeviceAuthority();
        using var other = new DeviceAuthority("Other CA");
        using var device = authority.Issue("kiosk-1");
        using var stranger = other.Issue("kiosk-2");
        using var parsed = ClientCertificateCheck.Authority(authority.AuthorityPem);
        var check = new ClientCertificateCheck(new FakeTimeProvider(DateTimeOffset.UtcNow));

        Assert.True(check.IsAccepted(s_route, parsed, device));
        Assert.False(check.IsAccepted(s_route, parsed, stranger));
        Assert.False(check.IsAccepted(s_route, parsed, null));
    }

    [Fact]
    public void An_expired_client_certificate_is_refused()
    {
        using var authority = new DeviceAuthority();
        using var device = authority.Issue("kiosk-1", DateTimeOffset.UtcNow.AddDays(-2));
        using var parsed = ClientCertificateCheck.Authority(authority.AuthorityPem);

        Assert.False(new ClientCertificateCheck(new FakeTimeProvider(DateTimeOffset.UtcNow)).IsAccepted(s_route, parsed, device));
    }

    private static RouteIdentity Identity(DateTimeOffset expires) =>
        new("shop.example.com", s_route, "rita@example.com", "Rita Sousa", ["staff"], expires.ToUnixTimeSeconds());
}
