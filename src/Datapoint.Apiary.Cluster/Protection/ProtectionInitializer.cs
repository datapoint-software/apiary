using System.Reflection;
using System.Security.Cryptography;
using Datapoint.Apiary.Cluster.State;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Datapoint.Apiary.Cluster.Protection;

public sealed partial class ProtectionInitializer(IClusterState cluster, TimeProvider time, ILogger<ProtectionInitializer> logger) : BackgroundService
{
    private const int FirstSchema = 6;
    private static readonly TimeSpan s_interval = TimeSpan.FromMinutes(1);

    public static bool IsDue(ApiaryState state) =>
        state.Protection?.ChallengeKey is null && state.ClusterId is not null && StateSchema.Supported(state) >= FirstSchema;

    public static ClusterProtection Initialized(ApiaryState state, DateTimeOffset now, string version, string challengeKey) =>
        (state.Protection ?? ClusterProtection.Upgraded with { Upgrade = new ProtectionUpgrade(now, version) }) with { ChallengeKey = challengeKey };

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
        var state = cluster.Current;
        var protection = Initialized(state, now, Version(), Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)));
        await cluster.AppendAsync(new StateEntry(Guid.CreateVersion7(now), now, [new ClusterProtectionSaved(protection)]), cancellationToken);
        if (state.Protection is not null)
        {
            return;
        }

        LogUpgraded();
    }

    private static string Version() =>
        typeof(ProtectionInitializer).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion.Split('+')[0] ?? "unknown";

    [LoggerMessage(Level = LogLevel.Information, Message = "Protection starts in monitor mode after the upgrade, until an Administrator turns it on")]
    private partial void LogUpgraded();

    [LoggerMessage(Level = LogLevel.Error, Message = "Couldn't set up protection")]
    private partial void LogFailed(Exception exception);
}
