using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Datapoint.Apiary.Cluster.Protection;
using Datapoint.Apiary.Management.Transactions;
using Datapoint.Mediator;

namespace Datapoint.Apiary.Management.Protection;

public sealed class SetRouteExtrasHandler(StateTransaction transaction) : ICommandHandler<SetRouteExtras>
{
    public ValueTask HandleAsync(SetRouteExtras command, CancellationToken cancellationToken = default) =>
        RouteProtectionChanges.Change(transaction, command.RouteId, p => p with
        {
            Extras = new RouteExtras
            {
                Countries = command.Countries is { } countries ? countries with { Codes = [.. countries.Codes.Select(c => c.Trim().ToUpperInvariant()).Distinct(StringComparer.Ordinal)] } : null,
                Datacenter = command.Datacenter,
                SignIn = command.SignIn is { } signIn ? new SignInGate([.. signIn.Groups.Select(g => g.Trim()).Where(g => g.Length > 0)], signIn.SendIdentity, p.Extras.SignIn?.CookieKey ?? Convert.ToBase64String(RandomNumberGenerator.GetBytes(32))) : null,
                ClientCertificates = command.ClientCertificates is { } certificates ? Certificates(certificates) : null,
                Paths = command.Paths is { } paths ? [.. paths.Select(path => path.Trim())] : null,
                ContentSecurityPolicy = command.ContentSecurityPolicy is { } policy ? policy with { Policy = policy.Policy.Trim() } : null,
                Json = command.Json,
            },
        });

    public static ClientCertificates Certificates(ClientCertificatesSettings settings)
    {
        using var authority = X509Certificate2.CreateFromPem(settings.AuthorityPem);
        return new ClientCertificates(authority.ExportCertificatePem(), authority.Subject, new DateTimeOffset(authority.NotAfter.ToUniversalTime(), TimeSpan.Zero), string.IsNullOrWhiteSpace(settings.Header) ? null : settings.Header.Trim());
    }
}
