using Datapoint.Apiary.Cluster.Protection;
using Datapoint.Apiary.Cluster.State;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Datapoint.Apiary.Proxy.Protection;

public sealed partial class ProtectionMaintenance(IClusterState cluster, PendingBans pending, ProtectionEvents events, TimeProvider time, ILogger<ProtectionMaintenance> logger) : BackgroundService
{
    public static readonly TimeSpan Interval = TimeSpan.FromSeconds(2);
    private static readonly TimeSpan s_pruneInterval = TimeSpan.FromMinutes(1);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var lastPrune = time.GetUtcNow();
        while (!stoppingToken.IsCancellationRequested)
        {
            await Task.Delay(Interval, time, stoppingToken);
            await WriteBansAsync(stoppingToken);
            if (time.GetUtcNow() - lastPrune < s_pruneInterval)
            {
                continue;
            }

            events.Prune();
            lastPrune = time.GetUtcNow();
        }
    }

    public async Task WriteBansAsync(CancellationToken cancellationToken)
    {
        if (pending.Count == 0 || !cluster.IsWritable)
        {
            return;
        }

        var batch = pending.Batch();
        try
        {
            var now = time.GetUtcNow();
            await cluster.AppendAsync(new StateEntry(Guid.CreateVersion7(now), now, [new BansAdded(batch)]), cancellationToken);
            pending.Written(batch);
        }
        catch (Exception exception) when (exception is ClusterUnavailableException or ClusterUpgradingException or HttpRequestException or TimeoutException)
        {
            LogBansKept(exception, batch.Count);
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Couldn't share {Count} bans with the other replicas yet; this replica keeps enforcing them")]
    private partial void LogBansKept(Exception exception, int count);
}
