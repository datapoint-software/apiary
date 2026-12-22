using Datapoint.Apiary.Cluster.Protection;
using Datapoint.Apiary.Cluster.Routes;
using Datapoint.Apiary.Cluster.SingleSignOn;
using Datapoint.Apiary.Management.Errors;
using Datapoint.Apiary.Management.Protection;
using Datapoint.Apiary.Management.Tests.Fakes;
using Datapoint.Apiary.Testing;
using Datapoint.Apiary.Testing.Certificates;
using static Datapoint.Apiary.Testing.Builders.StateBuilders;

namespace Datapoint.Apiary.Management.Tests.Protection;

public sealed class RouteExtrasTests : IDisposable
{
    private readonly ManagementHost _host = new();
    private readonly Route _route;

    public RouteExtrasTests()
    {
        _route = ARoute(_host.AProjectIn().Id);
        _host.Seed(new RouteSaved(_route));
        _host.SignedIn();
    }

    private RouteExtras Extras => _host.State.Routes[_route.Id].Protection!.Extras;

    public void Dispose() => _host.Dispose();

    [Fact]
    public async Task Asking_visitors_to_sign_in_needs_single_sign_on() =>
        Assert.Contains($"SignIn: {ErrorCodes.ProtectionSignInNeedsSso}", await _host.ErrorsAsync(new SetRouteExtras(_route.Id, SignIn: new SignInSettings([], SendIdentity: true))));

    [Fact]
    public async Task Changing_who_may_sign_in_keeps_visitors_signed_in()
    {
        _host.Seed(new SsoSettingsSaved(SomeSsoSettings()));
        await _host.SendAsync(new SetRouteExtras(_route.Id, SignIn: new SignInSettings([" admins ", " "], SendIdentity: true)));
        var first = Extras.SignIn!;

        await _host.SendAsync(new SetRouteExtras(_route.Id, SignIn: new SignInSettings(["support"], SendIdentity: false)));

        Assert.Equal(["admins"], first.Groups);
        Assert.Equal(["support"], Extras.SignIn!.Groups);
        Assert.Equal(first.CookieKey, Extras.SignIn.CookieKey);
    }

    [Theory]
    [InlineData(" X-Client-Subject ", "X-Client-Subject")]
    [InlineData(" ", null)]
    public async Task Client_certificates_keep_the_authority_and_its_header(string header, string? kept)
    {
        await _host.SendAsync(new SetRouteExtras(_route.Id, ClientCertificates: new ClientCertificatesSettings(AuthorityPem(), header)));

        Assert.Equal(("CN=Test CA", kept), (Extras.ClientCertificates!.Subject, Extras.ClientCertificates.Header));
    }

    [Fact]
    public async Task A_certificate_that_isn_t_an_authority_is_refused()
    {
        var errors = await _host.ErrorsAsync(new SetRouteExtras(_route.Id, ClientCertificates: new ClientCertificatesSettings(TestCertificates.SelfSigned("shop.example.com").ChainPem)));

        Assert.Contains($"ClientCertificates: {ErrorCodes.ProtectionAuthorityInvalid}", errors);
    }

    [Fact]
    public void An_expired_authority_or_one_that_can_t_be_read_is_refused()
    {
        Assert.False(SetRouteExtrasValidator.IsAuthority(AuthorityPem(), TestClock.Now.AddYears(10)));
        Assert.False(SetRouteExtrasValidator.IsAuthority("-----BEGIN CERTIFICATE-----\nnonsense\n-----END CERTIFICATE-----", TestClock.Now));
    }

    [Theory]
    [InlineData("api")]
    [InlineData("/a b")]
    [InlineData(" ")]
    public async Task A_path_must_start_with_a_slash_and_have_no_spaces(string path) =>
        Assert.Contains($"Paths: {ErrorCodes.PathInvalid}", await _host.ErrorsAsync(new SetRouteExtras(_route.Id, Paths: [path])));

    [Fact]
    public async Task An_empty_list_of_paths_is_refused() =>
        Assert.Contains($"Paths: {ErrorCodes.PathInvalid}", await _host.ErrorsAsync(new SetRouteExtras(_route.Id, Paths: [])));

    [Theory]
    [InlineData(" ")]
    [InlineData("default-src 'self'\nX-Injected: 1")]
    [InlineData("default-src 'self'\rX-Injected: 1")]
    public async Task A_policy_can_t_be_empty_or_add_headers(string policy) =>
        Assert.Contains(
            $"ContentSecurityPolicy: {ErrorCodes.ProtectionCspInvalid}",
            await _host.ErrorsAsync(new SetRouteExtras(_route.Id, ContentSecurityPolicy: new ContentSecurityPolicy(policy, ReportOnly: true))));

    [Fact]
    public async Task A_policy_is_kept_without_the_spaces_around_it()
    {
        await _host.SendAsync(new SetRouteExtras(_route.Id, ContentSecurityPolicy: new ContentSecurityPolicy(" default-src 'self' ", ReportOnly: true)));

        Assert.Equal(new ContentSecurityPolicy("default-src 'self'", ReportOnly: true), Extras.ContentSecurityPolicy);
    }

    [Theory]
    [InlineData(0, 512)]
    [InlineData(257, 512)]
    [InlineData(32, 0)]
    [InlineData(32, 4097)]
    public async Task Json_limits_have_a_range(int depth, int kilobytes) =>
        Assert.Contains($"Json: {ErrorCodes.Range}", await _host.ErrorsAsync(new SetRouteExtras(_route.Id, Json: new JsonLimits(depth, kilobytes))));

    [Fact]
    public async Task Datacenters_can_be_blocked_once_there_is_a_list_of_them()
    {
        _host.Seed(new AddressListSaved(new AddressList(AnId(), "Clouds", "https://lists.example.com/clouds.txt", AddressListPurpose.Datacenter, TestClock.Now, null)));

        await _host.SendAsync(new SetRouteExtras(_route.Id, Datacenter: true));

        Assert.True(Extras.Datacenter);
    }

    [Theory]
    [InlineData("PT", null)]
    [InlineData(" es ", null)]
    [InlineData("PRT", ErrorCodes.ProtectionCountryCode)]
    [InlineData("P1", ErrorCodes.ProtectionCountryCode)]
    public void Countries_are_two_letter_codes(string code, string? error)
    {
        var validator = new SetRouteExtrasValidator(_host.Cluster, new FakeProtectionEnvironment { HasCountryFile = true }, _host.Time);

        var result = validator.Validate(new SetRouteExtras(_route.Id, Countries: new CountryRule(CountryMode.Block, [code])));

        Assert.Equal(error, result.Errors.SingleOrDefault()?.ErrorCode);
    }

    private static string AuthorityPem()
    {
        var chain = TestCertificates.IssuedByCa(includeCa: true, "shop.example.com").ChainPem;
        return chain[chain.LastIndexOf("-----BEGIN CERTIFICATE-----", StringComparison.Ordinal)..];
    }
}
