using Datapoint.Apiary.Cluster.Protection;
using Datapoint.Apiary.Cluster.State;
using Datapoint.Mediator;

namespace Datapoint.Apiary.Management.Protection;

public sealed class ListDenyListHandler(IClusterState cluster) : IQueryHandler<ListDenyList, IReadOnlyList<DenyEntry>>
{
    public ValueTask<IReadOnlyList<DenyEntry>> HandleAsync(ListDenyList query, CancellationToken cancellationToken = default) =>
        new([.. cluster.Current.DenyList.Values.OrderByDescending(e => e.At)]);
}
