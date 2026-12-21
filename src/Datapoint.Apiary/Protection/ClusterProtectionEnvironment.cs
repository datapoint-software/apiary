using System.Net;
using System.Text.Json;
using Datapoint.Apiary.Api;
using Datapoint.Apiary.Cluster.Join;
using Datapoint.Apiary.Cluster.Protection;
using Datapoint.Apiary.Cluster.Raft;
using Datapoint.Apiary.Cluster.State;
using Datapoint.Apiary.Management.Protection;
using Datapoint.Apiary.Proxy.Protection;
using Datapoint.Apiary.Proxy.Protection.Countries;
using Datapoint.Apiary.Telemetry;

namespace Datapoint.Apiary.Protection;

public sealed partial class ClusterProtectionEnvironment(
    RaftClusterState cluster,
    ClusterClient client,
    ProtectionEvents events,
    AddressListCache lists,
    LocalUnderAttack attack,
    CountryDatabase countries,
    TimeProvider time,
    ILogger<ClusterProtectionEnvironment> logger)
    : IProtectionEnvironment
{
    public const string Path = "protection-events";
    public const string CountryFileKey = CountryDatabase.FileKey;
    private static readonly TimeSpan s_reuseFor = TimeSpan.FromSeconds(5);
    private Reading? _reading;

    public bool HasCountryFile => countries.IsAvailable;

    public UnderAttack? ReplicaAttack => attack.Current;

    public AddressListStatusView? StatusOf(Guid listId) =>
        lists.StatusOf(listId) is { } status ? new AddressListStatusView(status.LoadedAt, status.Entries, status.Error) : null;

    public ValueTask<IReadOnlyList<SecurityEventView>> EventsAsync(CancellationToken cancellationToken)
    {
        var now = time.GetUtcNow();
        var reading = _reading;
        if (reading is null || now - reading.At > s_reuseFor)
        {
            reading = new Reading(now, GatherAsync());
            _reading = reading;
        }

        return new(reading.Result.WaitAsync(cancellationToken));
    }

    public static SecurityEventView View(SecurityEvent e) =>
        new(e.Reference, e.Minute, e.LastAt, JsonNamingPolicy.CamelCase.ConvertName(e.Outcome.ToString()), e.Reason, e.RouteId, e.Address, e.Country, e.Count, new VisitorSupplied(e.Method, e.Path, e.UserAgent));

    private async Task<IReadOnlyList<SecurityEventView>> GatherAsync()
    {
        var peers = await ReplicaPeers.ReachableAsync(cluster);
        var remote = await Task.WhenAll(peers.Select(FetchAsync));
        return [.. events.Snapshot().Concat(remote.OfType<List<SecurityEvent>>().SelectMany(r => r)).Select(View)];
    }

    private async Task<List<SecurityEvent>?> FetchAsync(IPAddress peer)
    {
        try
        {
            using var response = await client.GetAsync(peer, Path, CancellationToken.None);
            if (response.IsSuccessStatusCode)
            {
                return await response.Content.ReadFromJsonAsync<List<SecurityEvent>>(ApiJson.Options);
            }

            LogPeerRefused(logger, peer, (int)response.StatusCode);
            return null;
        }
        catch (Exception exception) when (exception is HttpRequestException or ClusterUnavailableException or OperationCanceledException)
        {
            LogPeerFailed(logger, peer, exception.Message);
            return null;
        }
    }

    private sealed record Reading(DateTimeOffset At, Task<IReadOnlyList<SecurityEventView>> Result);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Replica {Peer} answered {Status} when asked for its security events, so they aren't shown")]
    private static partial void LogPeerRefused(ILogger logger, IPAddress peer, int status);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Couldn't ask replica {Peer} for its security events, so they aren't shown: {Reason}")]
    private static partial void LogPeerFailed(ILogger logger, IPAddress peer, string reason);
}
