using Datapoint.Apiary.Cluster.Protection;
using Datapoint.Apiary.Cluster.State;
using Datapoint.Mediator;

namespace Datapoint.Apiary.Management.Protection;

public sealed class ListBansHandler(IClusterState cluster, TimeProvider time) : IQueryHandler<ListBans, IReadOnlyList<Ban>>
{
    public ValueTask<IReadOnlyList<Ban>> HandleAsync(ListBans query, CancellationToken cancellationToken = default)
    {
        var now = time.GetUtcNow();
        return new([.. cluster.Current.Bans.Values.Where(b => b.IsActive(now)).OrderByDescending(b => b.At)]);
    }
}
