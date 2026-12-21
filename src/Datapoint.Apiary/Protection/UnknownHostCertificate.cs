using System.Net.Security;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

namespace Datapoint.Apiary.Protection;

public sealed class UnknownHostCertificate(TimeProvider time)
{
    private static readonly TimeSpan s_lifetime = TimeSpan.FromDays(365);
    private readonly Lock _gate = new();
    private (SslStreamCertificateContext Context, DateTimeOffset Renew)? _current;

    public SslStreamCertificateContext Context()
    {
        var now = time.GetUtcNow();
        if (_current is { } current && now < current.Renew)
        {
            return current.Context;
        }

        lock (_gate)
        {
            if (_current is { } built && now < built.Renew)
            {
                return built.Context;
            }

            var context = SslStreamCertificateContext.Create(Create(now), additionalCertificates: null, offline: true);
            _current = (context, now + s_lifetime - TimeSpan.FromDays(1));
            return context;
        }
    }

    private static X509Certificate2 Create(DateTimeOffset now)
    {
        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var request = new CertificateRequest("CN=Apiary", key, HashAlgorithmName.SHA256);
        using var certificate = request.CreateSelfSigned(now.AddMinutes(-5), now + s_lifetime);
        return X509CertificateLoader.LoadPkcs12(certificate.Export(X509ContentType.Pkcs12), null);
    }
}
