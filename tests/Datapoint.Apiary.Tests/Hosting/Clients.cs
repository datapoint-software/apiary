using System.Net;
using System.Net.Sockets;

namespace Datapoint.Apiary.Tests.Hosting;

internal static class Clients
{
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Security", "CA5359", Justification = "Tests talk to an in-process Apiary on 127.0.0.1 with its self-signed certificates.")]
    public static HttpClient Admin(ApiaryApp app, bool useCookies = true, bool allowRedirects = true) =>
        new(new SocketsHttpHandler
        {
            UseCookies = useCookies,
            AllowAutoRedirect = allowRedirects,
            SslOptions = { RemoteCertificateValidationCallback = (_, _, _, _) => true },
        })
        {
            BaseAddress = new Uri($"https://127.0.0.1:{app.AdminPort}"),
        };

    [System.Diagnostics.CodeAnalysis.SuppressMessage("Security", "CA5359", Justification = "Tests talk to an in-process Apiary on 127.0.0.1 with its self-signed certificates.")]
    public static HttpClient Public(ApiaryApp app, bool https = false) =>
        new(new SocketsHttpHandler
        {
            AllowAutoRedirect = false,
            UseCookies = false,
            SslOptions = { RemoteCertificateValidationCallback = (_, _, _, _) => true },
            ConnectCallback = async (context, cancellationToken) =>
            {
                var socket = new Socket(SocketType.Stream, ProtocolType.Tcp) { NoDelay = true };
                await socket.ConnectAsync(IPAddress.Loopback, https ? app.HttpsPort : app.HttpPort, cancellationToken);
                return new NetworkStream(socket, ownsSocket: true);
            },
        });

    [System.Diagnostics.CodeAnalysis.SuppressMessage("Security", "CA5359", Justification = "Tests talk to an in-process Apiary on 127.0.0.1 with its self-signed certificates.")]
    public static HttpClient PublicHttps(ApiaryApp app, System.Security.Cryptography.X509Certificates.X509Certificate2? clientCertificate = null)
    {
        var handler = new SocketsHttpHandler
        {
            AllowAutoRedirect = false,
            UseCookies = false,
            SslOptions = { RemoteCertificateValidationCallback = (_, _, _, _) => true },
            ConnectCallback = async (_, cancellationToken) =>
            {
                var socket = new Socket(SocketType.Stream, ProtocolType.Tcp) { NoDelay = true };
                await socket.ConnectAsync(IPAddress.Loopback, app.HttpsPort, cancellationToken);
                return new NetworkStream(socket, ownsSocket: true);
            },
        };
        if (clientCertificate is not null)
        {
            handler.SslOptions.ClientCertificates = [clientCertificate];
        }

        return new HttpClient(handler);
    }
}
