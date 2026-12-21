using System.Collections.Frozen;
using System.Net.Security;
using System.Security.Authentication;
using System.Security.Cryptography.X509Certificates;
using Datapoint.Apiary.Certificates.Bundles;
using Datapoint.Apiary.Cluster.Certificates;
using Datapoint.Apiary.Cluster.State;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Primitives;

namespace Datapoint.Apiary.Certificates.Selection;

public sealed partial class CertificateSelector : IDisposable
{
    private readonly IClusterState _cluster;
    private readonly ILogger<CertificateSelector> _logger;
    private readonly IDisposable _subscription;
    private readonly Lock _gate = new();
    private Dictionary<string, SslStreamCertificateContext> _contexts = new(StringComparer.Ordinal);
    private FrozenDictionary<string, SslStreamCertificateContext> _byHost = FrozenDictionary<string, SslStreamCertificateContext>.Empty;
    private FrozenSet<string> _served = FrozenSet<string>.Empty;
    private FrozenSet<string> _askingForCertificates = FrozenSet<string>.Empty;
    private Dictionary<string, SslCertificateTrust?> _trusts = new(StringComparer.Ordinal);
    private long _builtAt = -1;

    public CertificateSelector(IClusterState cluster, ILogger<CertificateSelector> logger)
    {
        _cluster = cluster;
        _logger = logger;
        _subscription = ChangeToken.OnChange(cluster.GetChangeToken, Rebuild);
    }

    public bool Has(string host) => Current().ContainsKey(host.ToLowerInvariant());

    public SslServerAuthenticationOptions OptionsFor(string? serverName, Func<SslStreamCertificateContext>? unknownHosts = null)
    {
        var host = serverName?.ToLowerInvariant();
        if (host is not null && Current().TryGetValue(host, out var context))
        {
            return Served(host, context);
        }

        if (unknownHosts is null || _cluster.Current.Protection?.UnknownHosts is not Cluster.Protection.UnknownHosts.NotFoundPage || (host is not null && _served.Contains(host)))
        {
            throw new AuthenticationException("No certificate for this hostname.");
        }

        return new SslServerAuthenticationOptions { ServerCertificateContext = unknownHosts(), EnabledSslProtocols = Protocols() };
    }

    [System.Diagnostics.CodeAnalysis.SuppressMessage("Security", "CA5359", Justification = "Client certificates are checked per route against the route's own authority, in RouteExtrasGate; a certificate the handshake lets through without one only gets a 403.")]
    private SslServerAuthenticationOptions Served(string host, SslStreamCertificateContext context)
    {
        var asking = _askingForCertificates.Contains(host);
        return new SslServerAuthenticationOptions
        {
            ServerCertificateContext = context,
            EnabledSslProtocols = Protocols(),
            ClientCertificateRequired = asking,
            RemoteCertificateValidationCallback = asking ? AcceptClientCertificateForTheRouteToCheck : null,
        };
    }

    private SslProtocols Protocols() =>
        _cluster.Current.Protection?.Tls is Cluster.Protection.TlsVersions.Tls13Only ? SslProtocols.Tls13 : SslProtocols.Tls12 | SslProtocols.Tls13;

    private static bool AcceptClientCertificateForTheRouteToCheck(object sender, X509Certificate? certificate, X509Chain? chain, SslPolicyErrors errors) => true;

    public void Dispose() => _subscription.Dispose();

    private FrozenDictionary<string, SslStreamCertificateContext> Current()
    {
        if (_builtAt != _cluster.Current.Index)
        {
            Rebuild();
        }

        return _byHost;
    }

    private void Rebuild()
    {
        lock (_gate)
        {
            var state = _cluster.Current;
            if (_builtAt == state.Index)
            {
                return;
            }

            var automatic = state.Certificates.Values
                .Where(c => c.Source == CertificateSource.Automatic && c.Material is not null)
                .GroupBy(c => c.Name, StringComparer.Ordinal)
                .ToDictionary(g => g.Key, g => g.OrderByDescending(c => c.Material!.NotAfter).First(), StringComparer.Ordinal);
            var contexts = new Dictionary<string, SslStreamCertificateContext>(StringComparer.Ordinal);
            var byHost = new Dictionary<string, SslStreamCertificateContext>(StringComparer.Ordinal);
            var authorities = AuthoritiesByHost(state);
            var trusts = new Dictionary<string, SslCertificateTrust?>(StringComparer.Ordinal);
            foreach (var (host, certificate) in Served(state, automatic))
            {
                var authority = authorities.GetValueOrDefault(host);
                if (certificate?.Material is { } material && material.Covers(host) && ContextFor(certificate.Name, material, authority, contexts, trusts) is { } context)
                {
                    byHost[host] = context;
                }
            }

            _contexts = contexts;
            _trusts = trusts;
            _byHost = byHost.ToFrozenDictionary(StringComparer.Ordinal);
            _served = Served(state, automatic).Select(s => s.Host).ToFrozenSet(StringComparer.Ordinal);
            _askingForCertificates = authorities.Keys.ToFrozenSet(StringComparer.Ordinal);
            _builtAt = state.Index;
        }
    }

    private static IEnumerable<(string Host, Certificate? Certificate)> Served(ApiaryState state, Dictionary<string, Certificate> automatic)
    {
        foreach (var route in state.Routes.Values)
        {
            yield return (route.Host, route.CertificateId is { } id ? state.Certificates.GetValueOrDefault(id) : automatic.GetValueOrDefault(route.Host));
        }

        foreach (var redirect in state.Redirects.Values)
        {
            yield return (redirect.From, automatic.GetValueOrDefault(redirect.From));
        }
    }

    /// <summary>The authorities each hostname's routes accept client certificates from, as one key: a host with several routes asks for all of them.</summary>
    private static Dictionary<string, string> AuthoritiesByHost(ApiaryState state) =>
        state.Routes.Values
            .Where(r => r.Protection?.Extras.ClientCertificates is not null)
            .GroupBy(r => r.Host, StringComparer.Ordinal)
            .ToDictionary(
                g => g.Key,
                g => string.Join('\n', g.Select(r => r.Protection!.Extras.ClientCertificates!.AuthorityPem.Trim()).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal)),
                StringComparer.Ordinal);

    private SslStreamCertificateContext? ContextFor(
        string name, CertificateMaterial material, string? authorities, Dictionary<string, SslStreamCertificateContext> contexts, Dictionary<string, SslCertificateTrust?> trusts)
    {
        var key = authorities is null ? material.Thumbprint : $"{material.Thumbprint}|{Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(authorities)))}";
        if (contexts.TryGetValue(key, out var context))
        {
            return context;
        }

        context = _contexts.GetValueOrDefault(key) ?? Load(name, material, authorities is null ? null : TrustFor(authorities, trusts));
        if (context is not null)
        {
            contexts[key] = context;
        }

        return context;
    }

    /// <summary>
    /// Names the authorities in the handshake, so browsers offer only certificates they issued instead of every one the
    /// visitor has. Only Linux, where Apiary runs, can send them; elsewhere the handshake asks without names.
    /// </summary>
    private SslCertificateTrust? TrustFor(string authorities, Dictionary<string, SslCertificateTrust?> trusts)
    {
        if (trusts.TryGetValue(authorities, out var trust) || _trusts.TryGetValue(authorities, out trust))
        {
            trusts[authorities] = trust;
            return trust;
        }

        trust = OperatingSystem.IsLinux() ? SentTrust(authorities) : null;
        trusts[authorities] = trust;
        return trust;
    }

    private static SslCertificateTrust? SentTrust(string authorities)
    {
        var collection = new X509Certificate2Collection();
        try
        {
            collection.ImportFromPem(authorities);
        }
        catch (System.Security.Cryptography.CryptographicException)
        {
            return null;
        }

        return collection.Count == 0 ? null : SslCertificateTrust.CreateForX509Collection(collection, sendTrustInHandshake: true);
    }

    private SslStreamCertificateContext? Load(string name, CertificateMaterial material, SslCertificateTrust? trust)
    {
        try
        {
            return CertificateBundle.Context(material, trust);
        }
        catch (Exception exception) when (exception is ArgumentException or System.Security.Cryptography.CryptographicException)
        {
            LogLoadFailed(exception, name);
            return null;
        }
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "The certificate for {Name} can't be loaded, so its hostnames get no HTTPS")]
    private partial void LogLoadFailed(Exception exception, string name);
}
