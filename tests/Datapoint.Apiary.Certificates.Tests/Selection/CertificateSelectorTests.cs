using System.Security.Authentication;
using Datapoint.Apiary.Certificates.Bundles;
using Datapoint.Apiary.Certificates.Selection;
using Datapoint.Apiary.Cluster.Certificates;
using Datapoint.Apiary.Cluster.Protection;
using Datapoint.Apiary.Cluster.Redirects;
using Datapoint.Apiary.Cluster.Routes;
using Datapoint.Apiary.Cluster.State;
using Datapoint.Apiary.Testing;
using Datapoint.Apiary.Testing.Certificates;
using Microsoft.Extensions.Logging.Abstractions;
using static Datapoint.Apiary.Testing.Builders.StateBuilders;

namespace Datapoint.Apiary.Certificates.Tests.Selection;

public sealed class CertificateSelectorTests : IDisposable
{
    private readonly FakeClusterState _cluster = new();
    private readonly CertificateSelector _selector;

    public CertificateSelectorTests() => _selector = new CertificateSelector(_cluster, NullLogger<CertificateSelector>.Instance);

    public void Dispose()
    {
        _selector.Dispose();
        _cluster.Dispose();
    }

    [Fact]
    public async Task A_route_s_host_is_served_with_its_automatic_certificate()
    {
        await AppendAsync(new RouteSaved(ARoute(host: "shop.example.com")), new CertificateSaved(Automatic("shop.example.com")));

        Assert.NotNull(_selector.OptionsFor("shop.example.com").ServerCertificateContext);
    }

    [Fact]
    public async Task Hostnames_match_regardless_of_case()
    {
        await AppendAsync(new RouteSaved(ARoute(host: "shop.example.com")), new CertificateSaved(Automatic("shop.example.com")));

        Assert.True(_selector.Has("SHOP.Example.com"));
    }

    [Fact]
    public async Task A_route_with_an_uploaded_certificate_is_served_with_it()
    {
        var uploaded = Uploaded("*.example.com");
        await AppendAsync(new CertificateSaved(uploaded), new RouteSaved(ARoute(host: "shop.example.com") with { CertificateId = uploaded.Id }));

        Assert.True(_selector.Has("shop.example.com"));
    }

    [Fact]
    public async Task An_uploaded_certificate_serves_only_the_routes_that_use_it()
    {
        var uploaded = Uploaded("*.example.com");
        await AppendAsync(new CertificateSaved(uploaded), new RouteSaved(ARoute(host: "blog.example.com")));

        Assert.False(_selector.Has("blog.example.com"));
    }

    [Fact]
    public async Task A_certificate_that_doesn_t_cover_the_host_isn_t_served()
    {
        var uploaded = Uploaded("other.example.com");
        await AppendAsync(new CertificateSaved(uploaded), new RouteSaved(ARoute(host: "shop.example.com") with { CertificateId = uploaded.Id }));

        Assert.False(_selector.Has("shop.example.com"));
    }

    [Fact]
    public async Task A_redirect_s_host_is_served_with_its_automatic_certificate()
    {
        await AppendAsync(new RedirectSaved(ARedirect(from: "www.example.com")), new CertificateSaved(Automatic("www.example.com")));

        Assert.True(_selector.Has("www.example.com"));
    }

    [Fact]
    public async Task A_certificate_that_isn_t_used_by_a_route_isn_t_served()
    {
        await AppendAsync(new CertificateSaved(Automatic("shop.example.com")));

        Assert.False(_selector.Has("shop.example.com"));
    }

    [Fact]
    public async Task A_new_certificate_is_served_as_soon_as_it_s_saved()
    {
        await AppendAsync(new RouteSaved(ARoute(host: "shop.example.com")));
        var before = _selector.Has("shop.example.com");

        await AppendAsync(new CertificateSaved(Automatic("shop.example.com")));

        Assert.Equal((false, true), (before, _selector.Has("shop.example.com")));
    }

    [Fact]
    public void A_hostname_without_a_certificate_fails_the_handshake()
    {
        Assert.Throws<AuthenticationException>(() => _selector.OptionsFor("unknown.example.com"));
    }

    [Fact]
    public void A_handshake_without_a_hostname_fails()
    {
        Assert.Throws<AuthenticationException>(() => _selector.OptionsFor(null));
    }

    [Fact]
    public async Task Unknown_hostnames_get_the_fallback_certificate_only_when_protection_asks_for_the_404_page()
    {
        using var fallback = Fallback();
        Assert.Throws<AuthenticationException>(() => _selector.OptionsFor("unknown.example.com", () => fallback.Context));

        await AppendAsync(new ClusterProtectionSaved(ClusterProtection.NewCluster with { UnknownHosts = UnknownHosts.NotFoundPage }));

        Assert.Same(fallback.Context, _selector.OptionsFor("unknown.example.com", () => fallback.Context).ServerCertificateContext);
        Assert.Same(fallback.Context, _selector.OptionsFor(null, () => fallback.Context).ServerCertificateContext);
    }

    [Fact]
    public async Task A_route_s_hostname_waiting_for_its_certificate_never_gets_the_fallback()
    {
        using var fallback = Fallback();
        await AppendAsync(new RouteSaved(ARoute(host: "shop.example.com")), new ClusterProtectionSaved(ClusterProtection.NewCluster with { UnknownHosts = UnknownHosts.NotFoundPage }));

        Assert.Throws<AuthenticationException>(() => _selector.OptionsFor("shop.example.com", () => fallback.Context));
    }

    [Fact]
    public async Task Client_certificates_are_asked_for_only_on_hostnames_whose_route_needs_them()
    {
        var route = ARoute(host: "shop.example.com");
        var extras = new RouteExtras { ClientCertificates = new ClientCertificates("pem", "CN=Devices", DateTimeOffset.UtcNow.AddYears(1), null) };
        await AppendAsync(
            new RouteSaved(route), new CertificateSaved(Automatic("shop.example.com")),
            new RouteSaved(ARoute(host: "blog.example.com")), new CertificateSaved(Automatic("blog.example.com")),
            new RouteProtectionSaved(route.Id, new RouteProtection { Extras = extras }));

        Assert.True(_selector.OptionsFor("shop.example.com").ClientCertificateRequired);
        Assert.False(_selector.OptionsFor("blog.example.com").ClientCertificateRequired);
    }

    [Fact]
    public async Task The_handshake_names_the_authority_so_browsers_offer_only_its_certificates()
    {
        Assert.SkipUnless(OperatingSystem.IsLinux(), "Only Linux sends the accepted authorities in the handshake.");
        var authority = TestCertificates.SelfSigned("devices.example.com");
        using var authorityCertificate = System.Security.Cryptography.X509Certificates.X509Certificate2.CreateFromPem(authority.ChainPem);
        var route = ARoute(host: "shop.example.com");
        var extras = new RouteExtras { ClientCertificates = new ClientCertificates(authority.ChainPem, authorityCertificate.Subject, DateTimeOffset.UtcNow.AddYears(1), null) };
        await AppendAsync(new RouteSaved(route), new CertificateSaved(Automatic("shop.example.com")), new RouteProtectionSaved(route.Id, new RouteProtection { Extras = extras }));

        var issuers = await AcceptableIssuersAsync("shop.example.com");

        Assert.Contains(authorityCertificate.Subject, issuers);
    }

    [System.Diagnostics.CodeAnalysis.SuppressMessage("Security", "CA5359", Justification = "A test handshake against a self-signed certificate; it only reads which authorities the server names.")]
    private async Task<string[]> AcceptableIssuersAsync(string host)
    {
        var ct = TestContext.Current.CancellationToken;
        using var listener = new System.Net.Sockets.TcpListener(System.Net.IPAddress.Loopback, 0);
        listener.Start();
        using var client = new System.Net.Sockets.TcpClient();
        await client.ConnectAsync(System.Net.IPAddress.Loopback, ((System.Net.IPEndPoint)listener.LocalEndpoint).Port, ct);
        using var accepted = await listener.AcceptTcpClientAsync(ct);
        string[] issuers = [];
        await using var server = new System.Net.Security.SslStream(accepted.GetStream());
        await using var browser = new System.Net.Security.SslStream(
            client.GetStream(), leaveInnerStreamOpen: false, (_, _, _, _) => true, (_, _, _, _, acceptable) => { issuers = acceptable; return null!; });
        var serving = server.AuthenticateAsServerAsync(_selector.OptionsFor(host), ct);
        await browser.AuthenticateAsClientAsync(host);
        await serving;
        return issuers;
    }

    private static FallbackCertificate Fallback() => new();

    private sealed class FallbackCertificate : IDisposable
    {
        private readonly System.Security.Cryptography.X509Certificates.X509Certificate2 _certificate;

        public FallbackCertificate()
        {
            using var key = System.Security.Cryptography.ECDsa.Create();
            var request = new System.Security.Cryptography.X509Certificates.CertificateRequest("CN=Apiary", key, System.Security.Cryptography.HashAlgorithmName.SHA256);
            using var created = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(1));
            _certificate = System.Security.Cryptography.X509Certificates.X509CertificateLoader.LoadPkcs12(created.Export(System.Security.Cryptography.X509Certificates.X509ContentType.Pkcs12), null);
            Context = System.Net.Security.SslStreamCertificateContext.Create(_certificate, null, offline: true);
        }

        public System.Net.Security.SslStreamCertificateContext Context { get; }

        public void Dispose() => _certificate.Dispose();
    }

    [Fact]
    public async Task A_certificate_that_can_t_be_loaded_isn_t_served()
    {
        var broken = Automatic("shop.example.com");
        await AppendAsync(new RouteSaved(ARoute(host: "shop.example.com")), new CertificateSaved(broken with { Material = broken.Material! with { KeyPem = "broken" } }));

        Assert.False(_selector.Has("shop.example.com"));
    }

    private static Certificate Automatic(string host) => ACertificate(host) with { Material = Material(host) };

    private static Certificate Uploaded(string host) => ACertificate(host) with { Source = CertificateSource.Uploaded, Material = Material(host) };

    private static CertificateMaterial Material(string host)
    {
        var bundle = TestCertificates.SelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(30), host);
        return CertificateBundle.Check(bundle.ChainPem, bundle.KeyPem, DateTimeOffset.UtcNow).Material!;
    }

    private async Task AppendAsync(params IStateChange[] changes) =>
        await _cluster.AppendAsync(AnEntry(changes), TestContext.Current.CancellationToken);
}
