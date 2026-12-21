using Datapoint.Apiary.Cluster.Protection;
using Datapoint.Apiary.Cluster.State;
using Datapoint.Mediator;

namespace Datapoint.Apiary.Management.Protection;

public sealed class ListProtectionRulesHandler(IClusterState cluster) : IQueryHandler<ListProtectionRules, IReadOnlyList<ProtectionRule>>
{
    public ValueTask<IReadOnlyList<ProtectionRule>> HandleAsync(ListProtectionRules query, CancellationToken cancellationToken = default) =>
        new([.. cluster.Current.ProtectionRules.Values.OrderBy(r => r.At)]);
}
