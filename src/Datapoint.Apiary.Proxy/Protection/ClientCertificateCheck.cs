using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

namespace Datapoint.Apiary.Proxy.Protection;

public sealed class ClientCertificateCheck(TimeProvider time)
{
    private const int MaximumRemembered = 10_000;
    private static readonly TimeSpan s_remembered = TimeSpan.FromHours(1);
    private static readonly Oid s_clientAuthentication = new("1.3.6.1.5.5.7.3.2");
    private readonly ConcurrentDictionary<(Guid Route, string Thumbprint), DateTimeOffset> _accepted = new();

    public static X509Certificate2? Authority(string pem)
    {
        try
        {
            return X509Certificate2.CreateFromPem(pem);
        }
        catch (CryptographicException)
        {
            return null;
        }
    }

    public bool IsAccepted(Guid routeId, X509Certificate2? authority, X509Certificate2? certificate)
    {
        if (authority is null || certificate is null)
        {
            return false;
        }

        var now = time.GetUtcNow();
        var key = (routeId, certificate.Thumbprint + authority.Thumbprint);
        if (_accepted.TryGetValue(key, out var until) && until > now)
        {
            return true;
        }

        if (!Verify(authority, certificate, now))
        {
            return false;
        }

        Remember(key, now, new DateTimeOffset(certificate.NotAfter.ToUniversalTime(), TimeSpan.Zero));
        return true;
    }

    private void Remember((Guid Route, string Thumbprint) key, DateTimeOffset now, DateTimeOffset notAfter)
    {
        if (_accepted.Count >= MaximumRemembered)
        {
            _accepted.Clear();
        }

        _accepted[key] = notAfter < now + s_remembered ? notAfter : now + s_remembered;
    }

    private static bool Verify(X509Certificate2 authority, X509Certificate2 certificate, DateTimeOffset now)
    {
        using var chain = new X509Chain();
        chain.ChainPolicy.TrustMode = X509ChainTrustMode.CustomRootTrust;
        chain.ChainPolicy.CustomTrustStore.Add(authority);
        chain.ChainPolicy.RevocationMode = X509RevocationMode.NoCheck;
        chain.ChainPolicy.DisableCertificateDownloads = true;
        chain.ChainPolicy.VerificationTime = now.UtcDateTime;
        chain.ChainPolicy.ApplicationPolicy.Add(s_clientAuthentication);
        try
        {
            return chain.Build(certificate);
        }
        catch (CryptographicException)
        {
            return false;
        }
    }
}
