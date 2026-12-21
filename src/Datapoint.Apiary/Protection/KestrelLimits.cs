using Datapoint.Apiary.Cluster.Protection;
using Datapoint.Apiary.Cluster.State;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Primitives;

namespace Datapoint.Apiary.Protection;

public sealed class KestrelLimits(IClusterState cluster, IOptions<KestrelServerOptions> kestrel) : IHostedService, IDisposable
{
    private static readonly TimeSpan s_grace = TimeSpan.FromSeconds(5);
    private IDisposable? _subscription;
    private ConnectionLimits? _applied;

    public Task StartAsync(CancellationToken cancellationToken)
    {
        Apply();
        _subscription = ChangeToken.OnChange(cluster.GetChangeToken, Apply);
        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    public void Dispose() => _subscription?.Dispose();

    public static void Apply(KestrelServerLimits limits, ConnectionLimits wanted)
    {
        limits.RequestHeadersTimeout = TimeSpan.FromSeconds(wanted.HeaderTimeoutSeconds);
        limits.MinRequestBodyDataRate = new MinDataRate(wanted.MinimumBytesPerSecond, s_grace);
        limits.MinResponseDataRate = new MinDataRate(wanted.MinimumBytesPerSecond, s_grace);
        limits.Http2.MaxStreamsPerConnection = wanted.StreamsPerConnection;
        limits.MaxRequestHeadersTotalSize = wanted.HeaderKilobytes * 1024;
    }

    private void Apply()
    {
        var wanted = cluster.Current.Protection?.Limits ?? ConnectionLimits.Default;
        if (wanted == _applied)
        {
            return;
        }

        Apply(kestrel.Value.Limits, wanted);
        _applied = wanted;
    }
}
