using System.Collections.Concurrent;
using Datapoint.Apiary.Cluster.Protection;

namespace Datapoint.Apiary.Proxy.Protection;

public sealed class PendingBans
{
    public const int BatchSize = 500;
    private readonly ConcurrentDictionary<string, Ban> _pending = new(StringComparer.Ordinal);
    private readonly Lock _gate = new();
    private NetworkSet _set = NetworkSet.Empty;

    public NetworkSet Pending => Volatile.Read(ref _set);

    public int Count => _pending.Count;

    public bool Contains(string network) => _pending.ContainsKey(network);

    public Ban? Find(string network) => _pending.GetValueOrDefault(network);

    public void Add(Ban ban)
    {
        _pending[ban.Network] = ban;
        Rebuild();
    }

    public IReadOnlyList<Ban> Batch() => [.. _pending.Values.OrderBy(b => b.At).Take(BatchSize)];

    public void Written(IReadOnlyList<Ban> bans)
    {
        foreach (var ban in bans)
        {
            _pending.TryRemove(new KeyValuePair<string, Ban>(ban.Network, ban));
        }

        Rebuild();
    }

    private void Rebuild()
    {
        lock (_gate)
        {
            Volatile.Write(ref _set, NetworkSet.From(_pending.Keys));
        }
    }
}
