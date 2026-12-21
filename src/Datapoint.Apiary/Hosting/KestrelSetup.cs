using System.Net;
using Datapoint.Apiary.Certificates.Selection;
using Datapoint.Apiary.Cluster.Raft;
using Datapoint.Apiary.Cluster.State;
using Datapoint.Apiary.Protection;
using Datapoint.Apiary.Proxy.Protection;
using Datapoint.Apiary.Replication;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using Microsoft.AspNetCore.Server.Kestrel.Https;
using Microsoft.Extensions.Options;

namespace Datapoint.Apiary.Hosting;

public static class KestrelSetup
{
    public static WebApplicationBuilder AddApiaryListeners(this WebApplicationBuilder builder)
    {
        builder.WebHost.ConfigureKestrel((context, kestrel) =>
        {
            var options = kestrel.ApplicationServices.GetRequiredService<IOptions<ApiaryOptions>>().Value;
            var allowlist = AdminAllowlist.Create(
                options.AdminRanges,
                kestrel.ApplicationServices.GetRequiredService<ILogger<AdminAllowlist>>());
            kestrel.AddServerHeader = false;
            var connections = kestrel.ApplicationServices.GetRequiredService<ProtectionConnections>();
            kestrel.ListenAnyIP(options.HttpPort, listen => listen.Use(next => connections.Guard(next, tls: false)));
            var certificates = kestrel.ApplicationServices.GetRequiredService<CertificateSelector>();
            var unknownHosts = kestrel.ApplicationServices.GetRequiredService<UnknownHostCertificate>();
            kestrel.ListenAnyIP(options.HttpsPort, listen =>
            {
                listen.Protocols = HttpProtocols.Http1AndHttp2AndHttp3;
                listen.DisableAltSvcHeader = true;
                listen.Use(next => connections.Guard(next, tls: true));
                listen.UseHttps(new TlsHandshakeCallbackOptions
                {
                    OnConnection = connection => ValueTask.FromResult(certificates.OptionsFor(connection.ClientHelloInfo.ServerName, unknownHosts.Context)),
                });
            });
            var admin = kestrel.ApplicationServices.GetRequiredService<AdminCertificates>();
            kestrel.ListenAnyIP(options.AdminPort, listen =>
            {
                listen.Protocols = HttpProtocols.Http1AndHttp2;
                listen.Use(allowlist.Guard);
                listen.UseHttps(new TlsHandshakeCallbackOptions { OnConnection = _ => ValueTask.FromResult(admin.Options()) });
            });
            ListenForReplicas(kestrel, options);
        });
        return builder;
    }

    private static void ListenForReplicas(KestrelServerOptions kestrel, ApiaryOptions options)
    {
        var cluster = kestrel.ApplicationServices.GetRequiredService<RaftClusterState>();
        var clusterOptions = kestrel.ApplicationServices.GetRequiredService<IOptions<ClusterOptions>>().Value;
        var starting = TemporaryCertificate.Create(kestrel.ApplicationServices.GetRequiredService<TimeProvider>());
        kestrel.Listen(clusterOptions.BindAddress ?? (clusterOptions.Mode is ClusterMode.Swarm ? IPAddress.Any : IPAddress.Loopback), options.ClusterPort, listen =>
        {
            listen.Protocols = HttpProtocols.Http1AndHttp2;
            listen.UseHttps(https =>
            {
                https.ServerCertificateSelector = (_, _) => cluster.Credentials?.Certificate ?? starting;
                https.ClientCertificateMode = ClientCertificateMode.AllowCertificate;
                https.AllowAnyClientCertificate();
            });
        });
    }
}
