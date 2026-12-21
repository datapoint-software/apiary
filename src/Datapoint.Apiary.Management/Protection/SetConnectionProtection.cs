using System.ComponentModel;
using Datapoint.Apiary.Cluster.Protection;
using Datapoint.Apiary.Cluster.Users;
using Datapoint.Apiary.Management.Authorization;
using Datapoint.Mediator;

namespace Datapoint.Apiary.Management.Protection;

[Action("protection.set-connections", "Sets the connection limits every replica applies to the public ports at every level, even Off: how long a client may take to send headers, the slowest upload and download, connections per address, HTTP/2 streams per connection, request header size, the TLS versions accepted, and what happens to TLS handshakes for hostnames without a route.")]
[Api]
[ModelContextProtocol]
[RequiresRole(Role.Administrator)]
public sealed record SetConnectionProtection(
    [property: Description("Seconds to receive request headers, 1 to 120. Default 10.")] int HeaderTimeoutSeconds,
    [property: Description("Slowest upload and download in bytes a second after 5 seconds, 0 to 100000. Default 240.")] int MinimumBytesPerSecond,
    [property: Description("Open connections per client address (IPv6 per /64), 10 to 100000. Default 200.")] int ConnectionsPerAddress,
    [property: Description("HTTP/2 streams per connection, 10 to 1000. Default 100.")] int StreamsPerConnection,
    [property: Description("Request headers in KB, 8 to 128. Default 32.")] int HeaderKilobytes,
    [property: Description("Modern (TLS 1.2 and 1.3) or Tls13Only.")] TlsVersions Tls = TlsVersions.Modern,
    [property: Description("Close, which ends handshakes without a certificate, or NotFoundPage.")] UnknownHosts UnknownHosts = UnknownHosts.Close)
    : ICommand;
