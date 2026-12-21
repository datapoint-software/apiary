using System.Net.Sockets;
using Datapoint.Apiary.Cluster.State;
using Datapoint.Apiary.Cluster.Streams;
using Datapoint.Apiary.Proxy.Network;
using Datapoint.Apiary.Proxy.Routing;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Primitives;

namespace Datapoint.Apiary.Proxy.Streams;

public sealed partial class StreamListeners(
    IClusterState cluster,
    TargetConnector connector,
    AddressAllowlists allowlists,
    StreamConnections connections,
    TimeProvider time,
    ILogger<StreamListeners> logger,
    Protection.ProtectionConnections? protection = null) : BackgroundService
{
    private static readonly TimeSpan s_retryEvery = TimeSpan.FromSeconds(30);
    private readonly Dictionary<(StreamProtocol Protocol, int Port), IStreamListener> _listeners = [];
    private readonly HashSet<(StreamProtocol Protocol, int Port)> _failed = [];
    private readonly SemaphoreSlim _changed = new(0);
    private IDisposable? _subscription;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _subscription = ChangeToken.OnChange(cluster.GetChangeToken, () => _changed.Release());
        try
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                await ReconcileAsync(cluster.Current);
                await _changed.WaitAsync(s_retryEvery, stoppingToken);
            }
        }
        catch (OperationCanceledException)
        {
        }
        finally
        {
            foreach (var listener in _listeners.Values)
            {
                await listener.DisposeAsync();
            }

            _listeners.Clear();
        }
    }

    public override void Dispose()
    {
        _subscription?.Dispose();
        _changed.Dispose();
        base.Dispose();
    }

    private async Task ReconcileAsync(ApiaryState state)
    {
        var wanted = state.StreamRoutes.Values
            .Where(s => !s.Disabled)
            .GroupBy(s => (s.Protocol, s.ListenPort))
            .ToDictionary(g => g.Key, g => (IReadOnlyList<StreamRoute>)[.. g.OrderBy(s => s.Id)]);
        foreach (var key in _listeners.Keys.Where(key => !wanted.ContainsKey(key)).ToList())
        {
            var listener = _listeners[key];
            _listeners.Remove(key);
            await listener.DisposeAsync();
        }

        foreach (var (key, routes) in wanted)
        {
            if (_listeners.TryGetValue(key, out var listener))
            {
                listener.Update(routes);
                continue;
            }

            Open(key, routes);
        }

        connections.Forget(state.StreamRoutes.Keys.ToHashSet());
    }

    private void Open((StreamProtocol Protocol, int Port) key, IReadOnlyList<StreamRoute> routes)
    {
        try
        {
            _listeners[key] = key.Protocol is StreamProtocol.Tcp
                ? new TcpStreamListener(key.Port, routes, connector, allowlists, connections, logger, protection is null ? null : protection.IsRefused)
                : new UdpStreamListener(key.Port, routes[0], connector, allowlists, connections, time, logger, protection is null ? null : protection.IsRefused);
            if (_failed.Remove(key))
            {
                LogListening(logger, key.Protocol, key.Port);
            }
        }
        catch (SocketException exception)
        {
            if (_failed.Add(key))
            {
                LogListenFailed(logger, key.Protocol, key.Port, exception.Message);
            }
        }
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Can't listen on {Protocol} port {Port} for a stream route: {Reason}. Trying again every 30 seconds.")]
    private static partial void LogListenFailed(ILogger logger, StreamProtocol protocol, int port, string reason);

    [LoggerMessage(Level = LogLevel.Information, Message = "Listening on {Protocol} port {Port} for a stream route")]
    private static partial void LogListening(ILogger logger, StreamProtocol protocol, int port);
}
