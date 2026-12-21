using System.Collections.Concurrent;

namespace Datapoint.Apiary.Proxy.Protection;

public sealed class AddressListCache
{
    private readonly ConcurrentDictionary<Guid, (NetworkSet Set, AddressListStatus Status)> _lists = new();
    private int _version;

    public int Version => Volatile.Read(ref _version);

    public NetworkSet SetOf(Guid listId) => _lists.TryGetValue(listId, out var list) ? list.Set : NetworkSet.Empty;

    public AddressListStatus? StatusOf(Guid listId) => _lists.TryGetValue(listId, out var list) ? list.Status : null;

    public void Loaded(Guid listId, NetworkSet set, DateTimeOffset at)
    {
        _lists[listId] = (set, new AddressListStatus(listId, at, set.Count, null, null));
        Interlocked.Increment(ref _version);
    }

    public void Failed(Guid listId, string error, DateTimeOffset at) =>
        _lists.AddOrUpdate(
            listId,
            _ => (NetworkSet.Empty, new AddressListStatus(listId, null, 0, error, at)),
            (_, existing) => (existing.Set, existing.Status with { Error = error, FailedAt = at }));

    public void Forget(Guid listId)
    {
        if (!_lists.TryRemove(listId, out _))
        {
            return;
        }

        Interlocked.Increment(ref _version);
    }
}
