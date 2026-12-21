using Datapoint.Apiary.Cluster.Protection;

namespace Datapoint.Apiary.Management.Protection;

public sealed record RouteExtrasView(
    CountryRule? Countries,
    bool Datacenter,
    SignInSettings? SignIn,
    ClientCertificatesView? ClientCertificates,
    IReadOnlyList<string>? Paths,
    ContentSecurityPolicy? ContentSecurityPolicy,
    JsonLimits? Json)
{
    public static RouteExtrasView Of(RouteExtras extras) => new(
        extras.Countries,
        extras.Datacenter,
        extras.SignIn is { } signIn ? new SignInSettings(signIn.Groups, signIn.SendIdentity) : null,
        extras.ClientCertificates is { } certificates ? new ClientCertificatesView(certificates.Subject, certificates.Expires, certificates.Header, certificates.AuthorityPem) : null,
        extras.Paths,
        extras.ContentSecurityPolicy,
        extras.Json);
}
