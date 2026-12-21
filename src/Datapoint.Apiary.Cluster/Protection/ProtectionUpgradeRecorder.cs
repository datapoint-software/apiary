using System.Reflection;
using Datapoint.Apiary.Cluster.State;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Datapoint.Apiary.Cluster.Protection;

public sealed partial class ProtectionUpgradeRecorder(IClusterState cluster, TimeProvider time, ILogger<ProtectionUpgradeRecorder> logger) : BackgroundService
{
    private const int FirstSchema = 6;
    private static readonly TimeSpan s_interval = TimeSpan.FromMinutes(1);

    public static bool IsDue(ApiaryState state) =>
        state.Protection is null && state.ClusterId is not null && StateSchema.Supported(state) >= FirstSchema;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            await Task.Delay(s_interval, time, stoppingToken);
            try
            {
                await RecordIfDueAsync(stoppingToken);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                LogFailed(exception);
            }
        }
    }

    public async Task RecordIfDueAsync(CancellationToken cancellationToken)
    {
        if (!cluster.IsLeader || !cluster.IsWritable || !IsDue(cluster.Current))
        {
            return;
        }

        var now = time.GetUtcNow();
        var protection = ClusterProtection.Upgraded with { Upgrade = new ProtectionUpgrade(now, Version()) };
        await cluster.AppendAsync(new StateEntry(Guid.CreateVersion7(now), now, [new ClusterProtectionSaved(protection)]), cancellationToken);
        LogRecorded();
    }

    private static string Version() =>
        typeof(ProtectionUpgradeRecorder).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion.Split('+')[0] ?? "unknown";

    [LoggerMessage(Level = LogLevel.Information, Message = "Protection starts in monitor mode after the upgrade, until an Administrator turns it on")]
    private partial void LogRecorded();

    [LoggerMessage(Level = LogLevel.Error, Message = "Couldn't record the protection upgrade")]
    private partial void LogFailed(Exception exception);
}
