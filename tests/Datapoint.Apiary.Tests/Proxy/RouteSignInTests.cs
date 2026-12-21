using System.Net;
using System.Text.Json.Nodes;
using Datapoint.Apiary.Certificates.Bundles;
using Datapoint.Apiary.Cluster.Certificates;
using Datapoint.Apiary.Cluster.Protection;
using Datapoint.Apiary.Cluster.Routes;
using Datapoint.Apiary.Cluster.SingleSignOn;
using Datapoint.Apiary.Proxy.Protection.SignIn;
using Datapoint.Apiary.SingleSignOn;
using Datapoint.Apiary.Testing.Certificates;
using Datapoint.Apiary.Tests.Hosting;
using Datapoint.Apiary.Tests.SingleSignOn;
using Microsoft.Extensions.DependencyInjection;
using static Datapoint.Apiary.Testing.Builders.StateBuilders;
using static Datapoint.Apiary.Tests.SingleSignOn.IdentityClaims;

namespace Datapoint.Apiary.Tests.Proxy;

public sealed class RouteSignInTests : IAsyncLifetime
{
    private static readonly string[] s_otherGroups = ["contractors"];
    private readonly FakeIdentityProvider _provider = new();
    private ApiaryApp _app = null!;
    private Backend _web = null!;
    private HttpClient _client = null!;
    private Route _route = null!;

    public async ValueTask InitializeAsync()
    {
        _app = await ApiaryApp.StartAsync(() => new ApiaryApp
        {
            TestServices = services => services.AddHttpClient(SsoProviders.ClientName).ConfigurePrimaryHttpMessageHandler(() => _provider),
        });
        _web = await Backend.StartAsync("web");
        _client = Clients.PublicHttps(_app);
        var bundle = TestCertificates.SelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(30), "shop.example.com");
        var certificate = ACertificate("shop.example.com") with
        {
            Source = CertificateSource.Uploaded,
            Material = CertificateBundle.Check(bundle.ChainPem, bundle.KeyPem, DateTimeOffset.UtcNow, requireCompleteChain: false).Material,
        };
        _route = ARoute(host: "shop.example.com") with { Targets = [new RouteTarget(_web.Address.ToString(), _web.Port, 100)], CertificateId = certificate.Id };
        var settings = SomeSsoSettings() with { Issuer = _provider.Issuer.TrimEnd('/'), ClientId = _provider.ClientId, ClientSecret = _provider.ClientSecret };
        await _app.SeedAsync(
            new SsoSettingsSaved(settings),
            new CertificateSaved(certificate),
            new RouteSaved(_route),
            new RouteProtectionSaved(_route.Id, new RouteProtection { Extras = new RouteExtras { SignIn = new SignInGate(["admins"], SendIdentity: true, Convert.ToBase64String(new byte[32])) } }));
    }

    public async ValueTask DisposeAsync()
    {
        _client.Dispose();
        await _web.DisposeAsync();
        await _app.DisposeAsync();
    }

    [Fact]
    public async Task A_visitor_signs_in_and_the_app_learns_who_they_are()
    {
        var cookie = await SignInAsync(APerson(), "/cart?id=1");

        using var response = await GetAsync("/cart?id=1", cookie);
        var body = JsonNode.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken))!;

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(("rita@example.com", "Rita Sousa", "admins"), (Header(body, "x-apiary-user-email"), Header(body, "x-apiary-user-name"), Header(body, "x-apiary-user-groups")));
        Assert.DoesNotContain(RouteSignInCookie.Prefix, Header(body, "cookie") ?? "", StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_browser_without_a_sign_in_is_sent_to_sign_in()
    {
        using var response = await GetAsync("/cart", cookie: null, html: true);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal($"/.apiary/sign-in?route={_route.Id:N}&next=%2Fcart", response.Headers.Location?.ToString());
    }

    [Fact]
    public async Task An_api_client_without_a_sign_in_gets_a_401()
    {
        using var response = await GetAsync("/api/items", cookie: null);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Someone_outside_the_route_s_groups_is_refused()
    {
        using var response = await FinishAsync(APerson().With("groups", s_otherGroups), "/");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.False(response.Headers.Contains("Set-Cookie") && response.Headers.GetValues("Set-Cookie").Any(c => c.StartsWith(RouteSignInCookie.Name(_route.Id), StringComparison.Ordinal)));
    }

    [Fact]
    public async Task A_callback_without_its_flow_cookie_does_nothing()
    {
        var (authorize, _) = await StartAsync("/");
        var callback = _provider.Authorize(authorize, APerson());

        using var response = await GetAsync(callback.PathAndQuery, cookie: null);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task A_sign_in_cookie_from_another_route_doesn_t_work_here()
    {
        var other = Convert.ToBase64String(Enumerable.Repeat((byte)7, 32).ToArray());
        var forged = RouteSignInCookie.Create(
            new SignInGate([], true, other),
            new RouteIdentity("shop.example.com", _route.Id, "eve@example.com", "Eve", ["admins"], DateTimeOffset.UtcNow.AddHours(1).ToUnixTimeSeconds()));

        using var response = await GetAsync("/", $"{RouteSignInCookie.Name(_route.Id)}={forged}");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task A_sign_in_lasts_an_hour_then_apiary_asks_the_provider_again_silently()
    {
        var gate = new SignInGate(["admins"], SendIdentity: true, Convert.ToBase64String(new byte[32]));
        var ended = RouteSignInCookie.Create(gate, new RouteIdentity("shop.example.com", _route.Id, "rita@example.com", "Rita Sousa", ["admins"], DateTimeOffset.UtcNow.AddMinutes(-1).ToUnixTimeSeconds()));

        using var gated = await GetAsync("/cart", $"{RouteSignInCookie.Name(_route.Id)}={ended}", html: true);
        using var started = await GetAsync(gated.Headers.Location!.ToString(), cookie: null);

        Assert.Equal($"/.apiary/sign-in?route={_route.Id:N}&next=%2Fcart&silent=1", gated.Headers.Location?.ToString());
        Assert.Contains("prompt=none", started.Headers.Location!.Query, StringComparison.Ordinal);
        Assert.Equal(TimeSpan.FromHours(1), RouteSignInCookie.Lifetime);
    }

    [Fact]
    public async Task A_silent_sign_in_the_provider_can_t_finish_asks_the_person()
    {
        var ended = RouteSignInCookie.Name(_route.Id) + "=ended";
        using var gated = await GetAsync("/cart", ended, html: true);
        using var started = await GetAsync(gated.Headers.Location!.ToString(), cookie: null);
        var callback = _provider.Deny(started.Headers.Location!, "login_required");

        using var response = await GetAsync(callback.PathAndQuery, Cookie(started, RouteSignInCookie.FlowName));

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal($"/.apiary/sign-in?route={_route.Id:N}&next=%2Fcart", response.Headers.Location?.ToString());
    }

    private async Task<string> SignInAsync(Dictionary<string, object?> claims, string next)
    {
        using var finished = await FinishAsync(claims, next);
        Assert.Equal((HttpStatusCode.Redirect, next), (finished.StatusCode, finished.Headers.Location?.ToString()));
        return Cookie(finished, RouteSignInCookie.Name(_route.Id));
    }

    private async Task<HttpResponseMessage> FinishAsync(Dictionary<string, object?> claims, string next)
    {
        var (authorize, flow) = await StartAsync(next);
        var callback = _provider.Authorize(authorize, claims);
        Assert.Equal("https://shop.example.com/.apiary/sign-in/callback", callback.GetLeftPart(UriPartial.Path));
        return await GetAsync(callback.PathAndQuery, flow);
    }

    private async Task<(Uri Authorize, string Flow)> StartAsync(string next)
    {
        using var gated = await GetAsync(next, cookie: null, html: true);
        using var started = await GetAsync(gated.Headers.Location!.ToString(), cookie: null);
        Assert.Equal(HttpStatusCode.Redirect, started.StatusCode);
        return (started.Headers.Location!, Cookie(started, RouteSignInCookie.FlowName));
    }

    private async Task<HttpResponseMessage> GetAsync(string pathAndQuery, string? cookie, bool html = false)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "https://shop.example.com" + pathAndQuery);
        if (cookie is not null)
        {
            request.Headers.TryAddWithoutValidation("Cookie", cookie);
        }

        if (html)
        {
            request.Headers.TryAddWithoutValidation("Accept", "text/html");
            request.Headers.TryAddWithoutValidation("User-Agent", "Mozilla/5.0 (Macintosh; Intel Mac OS X 14_0) AppleWebKit/605.1.15 Safari/605.1.15");
        }

        return await _client.SendAsync(request, TestContext.Current.CancellationToken);
    }

    private static string Cookie(HttpResponseMessage response, string name)
    {
        var header = response.Headers.GetValues("Set-Cookie").First(c => c.StartsWith(name + "=", StringComparison.Ordinal));
        return header[..header.IndexOf(';', StringComparison.Ordinal)];
    }

    private static string? Header(JsonNode body, string name) => body["headers"]![name]?.GetValue<string>();
}
