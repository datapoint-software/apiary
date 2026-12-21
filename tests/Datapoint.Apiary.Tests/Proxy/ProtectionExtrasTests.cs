using System.Net;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Text.Json.Nodes;
using Datapoint.Apiary.Certificates.Bundles;
using Datapoint.Apiary.Cluster.Certificates;
using Datapoint.Apiary.Cluster.Protection;
using Datapoint.Apiary.Cluster.Proxies;
using Datapoint.Apiary.Cluster.Routes;
using Datapoint.Apiary.Proxy.Protection.Countries;
using Datapoint.Apiary.Testing.Certificates;
using Datapoint.Apiary.Tests.Hosting;
using Datapoint.Apiary.Tests.Proxy.Protection;
using static Datapoint.Apiary.Testing.Builders.StateBuilders;

namespace Datapoint.Apiary.Tests.Proxy;

public sealed class ProtectionExtrasTests : IAsyncLifetime
{
    private static readonly ClusterProtection s_enforcing = ClusterProtection.NewCluster with { ChallengeKey = Convert.ToBase64String(new byte[32]) };
    private readonly string _countryFile = Path.Combine(Path.GetTempPath(), $"apiary-countries-{Guid.NewGuid():N}.mmdb");
    private ApiaryApp _app = null!;
    private Backend _web = null!;
    private HttpClient _client = null!;
    private Certificate _certificate = null!;

    public async ValueTask InitializeAsync()
    {
        await File.WriteAllBytesAsync(_countryFile, MaxMindWriter.Countries(24, ("203.0.113.0/24", "PT"), ("198.51.100.0/24", "ES")), TestContext.Current.CancellationToken);
        _app = await ApiaryApp.StartAsync(new Dictionary<string, string>(StringComparer.Ordinal) { [CountryDatabase.FileKey] = _countryFile });
        _web = await Backend.StartAsync("web");
        _client = Clients.Public(_app);
        var bundle = TestCertificates.SelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(30), "shop.example.com");
        _certificate = ACertificate("shop.example.com") with
        {
            Source = CertificateSource.Uploaded,
            Material = CertificateBundle.Check(bundle.ChainPem, bundle.KeyPem, DateTimeOffset.UtcNow, requireCompleteChain: false).Material,
        };
        await _app.SeedAsync(new ClusterProtectionSaved(s_enforcing), new CertificateSaved(_certificate));
    }

    public async ValueTask DisposeAsync()
    {
        _client.Dispose();
        await _web.DisposeAsync();
        await _app.DisposeAsync();
        File.Delete(_countryFile);
    }

    [Fact]
    public async Task Only_the_listed_paths_reach_the_app()
    {
        await SeedAsync(new RouteExtras { Paths = ["/api"] });

        using var api = await SendAsync(HttpMethod.Get, "/api/items");
        using var other = await SendAsync(HttpMethod.Get, "/admin");

        Assert.Equal((HttpStatusCode.OK, HttpStatusCode.NotFound), (api.StatusCode, other.StatusCode));
    }

    [Fact]
    public async Task Json_limits_refuse_deep_and_large_bodies_and_pass_the_rest()
    {
        await SeedAsync(new RouteExtras { Json = new JsonLimits(3, 1) });

        using var deep = await SendAsync(HttpMethod.Post, "/api", json: "[[[[1]]]]");
        using var large = await SendAsync(HttpMethod.Post, "/api", json: "[\"" + new string('a', 2000) + "\"]");
        using var fine = await SendAsync(HttpMethod.Post, "/api", json: """{"a":[1]}""");

        Assert.Equal((HttpStatusCode.BadRequest, HttpStatusCode.RequestEntityTooLarge, HttpStatusCode.OK), (deep.StatusCode, large.StatusCode, fine.StatusCode));
        Assert.Equal(9, (await ReadAsync(fine))["received"]!.GetValue<long>());
    }

    [Fact]
    public async Task Json_limits_apply_even_when_protection_is_off()
    {
        await SeedAsync(new RouteExtras { Json = new JsonLimits(1, 1) }, ProtectionLevel.Off);

        using var deep = await SendAsync(HttpMethod.Post, "/api", json: "[[1]]");

        Assert.Equal(HttpStatusCode.BadRequest, deep.StatusCode);
    }

    [Theory]
    [InlineData(CountryMode.Allow, "198.51.100.7", HttpStatusCode.OK)]
    [InlineData(CountryMode.Allow, "203.0.113.7", HttpStatusCode.Forbidden)]
    [InlineData(CountryMode.Allow, "192.0.2.7", HttpStatusCode.Forbidden)]
    [InlineData(CountryMode.Block, "198.51.100.7", HttpStatusCode.Forbidden)]
    [InlineData(CountryMode.Block, "203.0.113.7", HttpStatusCode.OK)]
    [InlineData(CountryMode.Block, "192.0.2.7", HttpStatusCode.OK)]
    public async Task Countries_are_allowed_or_blocked_from_the_country_file(CountryMode mode, string visitor, HttpStatusCode status)
    {
        await _app.SeedAsync(new TrustedProxySaved(new TrustedProxy(AnId(), "127.0.0.1", null)));
        await SeedAsync(new RouteExtras { Countries = new CountryRule(mode, ["ES"]) });

        using var response = await SendAsync(HttpMethod.Get, "/", headers: ("X-Forwarded-For", visitor));

        Assert.Equal(status, response.StatusCode);
    }

    [Fact]
    public async Task A_local_visitor_passes_an_allow_list_only_when_it_reaches_apiary_directly()
    {
        await SeedAsync(new RouteExtras { Countries = new CountryRule(CountryMode.Allow, ["ES"]) });

        using var direct = await SendAsync(HttpMethod.Get, "/");
        using var forwarded = await SendAsync(HttpMethod.Get, "/", headers: ("X-Forwarded-For", "198.51.100.7"));

        Assert.Equal((HttpStatusCode.OK, HttpStatusCode.Forbidden), (direct.StatusCode, forwarded.StatusCode));
        var events = _app.Services.GetService(typeof(Datapoint.Apiary.Proxy.Protection.ProtectionEvents)) as Datapoint.Apiary.Proxy.Protection.ProtectionEvents;
        Assert.Contains(events!.Snapshot(), e => e.Reason == "forwarded");
    }

    [Fact]
    public async Task A_blocked_country_shows_up_in_security_events_with_its_country()
    {
        await _app.SeedAsync(new TrustedProxySaved(new TrustedProxy(AnId(), "127.0.0.1", null)));
        await SeedAsync(new RouteExtras { Countries = new CountryRule(CountryMode.Block, ["PT"]) });

        using var response = await SendAsync(HttpMethod.Get, "/", headers: ("X-Forwarded-For", "203.0.113.7"));

        var events = _app.Services.GetService(typeof(Datapoint.Apiary.Proxy.Protection.ProtectionEvents)) as Datapoint.Apiary.Proxy.Protection.ProtectionEvents;
        Assert.Contains(events!.Snapshot(), e => e.Reason == "countries" && e.Country == "PT");
    }

    [Fact]
    public async Task Identity_headers_from_the_visitor_never_reach_the_app()
    {
        await SeedAsync(RouteExtras.None);

        using var response = await SendAsync(HttpMethod.Get, "/", headers: ("X-Apiary-User-Email", "ceo@example.com"));

        Assert.Null((await ReadAsync(response))["headers"]!["x-apiary-user-email"]);
    }

    [Fact]
    public async Task A_client_certificate_from_the_route_s_authority_gets_in()
    {
        using var devices = new DeviceAuthority();
        using var device = devices.Issue("kiosk-1");
        await SeedAsync(new RouteExtras
        {
            ClientCertificates = new ClientCertificates(devices.AuthorityPem, "CN=Devices CA", DateTimeOffset.UtcNow.AddYears(1), "X-Client-Subject"),
        }, https: true);
        using var withCertificate = Https(device);
        using var without = Https(null);

        using var allowed = await withCertificate.GetAsync(new Uri("https://shop.example.com/"), TestContext.Current.CancellationToken);
        using var refused = await without.GetAsync(new Uri("https://shop.example.com/"), TestContext.Current.CancellationToken);

        Assert.Equal((HttpStatusCode.OK, HttpStatusCode.Forbidden), (allowed.StatusCode, refused.StatusCode));
        Assert.Equal("CN=kiosk-1", (await ReadAsync(allowed))["headers"]!["x-client-subject"]!.GetValue<string>());
    }

    [Fact]
    public async Task A_client_certificate_from_another_authority_is_refused()
    {
        using var devices = new DeviceAuthority();
        using var others = new DeviceAuthority("Other CA");
        using var stranger = others.Issue("kiosk-9");
        await SeedAsync(new RouteExtras { ClientCertificates = new ClientCertificates(devices.AuthorityPem, "CN=Devices CA", DateTimeOffset.UtcNow.AddYears(1), null) }, https: true);
        using var client = Https(stranger);

        using var response = await client.GetAsync(new Uri("https://shop.example.com/"), TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Unknown_hostnames_get_the_not_found_page_when_asked_to()
    {
        await SeedAsync(RouteExtras.None, https: true);
        await _app.SeedAsync(new ClusterProtectionSaved(s_enforcing with { UnknownHosts = UnknownHosts.NotFoundPage }));
        using var client = Https(null);

        using var response = await client.GetAsync(new Uri("https://other.example.com/"), TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Unknown_hostnames_close_the_handshake_by_default()
    {
        await SeedAsync(RouteExtras.None, https: true);
        using var client = Https(null);

        await Assert.ThrowsAsync<HttpRequestException>(() => client.GetAsync(new Uri("https://other.example.com/"), TestContext.Current.CancellationToken));
    }

    private async Task SeedAsync(RouteExtras extras, ProtectionLevel? level = null, bool https = false)
    {
        var route = ARoute(host: "shop.example.com") with { Targets = [new RouteTarget(_web.Address.ToString(), _web.Port, 100)], CertificateId = https ? _certificate.Id : null };
        await _app.SeedAsync(new RouteSaved(route), new RouteProtectionSaved(route.Id, new RouteProtection { Level = level, Extras = extras }));
    }

    private async Task<HttpResponseMessage> SendAsync(HttpMethod method, string path, string? json = null, params (string Name, string Value)[] headers)
    {
        using var request = new HttpRequestMessage(method, $"http://shop.example.com{path}");
        if (json is not null)
        {
            request.Content = new StringContent(json, Encoding.UTF8, "application/json");
        }

        foreach (var (name, value) in headers)
        {
            request.Headers.TryAddWithoutValidation(name, value);
        }

        return await _client.SendAsync(request, TestContext.Current.CancellationToken);
    }

    private static async Task<JsonNode> ReadAsync(HttpResponseMessage response) =>
        JsonNode.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken))!;

    private HttpClient Https(X509Certificate2? certificate) => Clients.PublicHttps(_app, certificate);
}
