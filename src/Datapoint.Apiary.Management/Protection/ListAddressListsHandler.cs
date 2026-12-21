using Datapoint.Apiary.Cluster.State;
using Datapoint.Mediator;

namespace Datapoint.Apiary.Management.Protection;

public sealed class ListAddressListsHandler(IClusterState cluster, IProtectionEnvironment environment) : IQueryHandler<ListAddressLists, IReadOnlyList<AddressListView>>
{
    public ValueTask<IReadOnlyList<AddressListView>> HandleAsync(ListAddressLists query, CancellationToken cancellationToken = default) =>
        new([.. cluster.Current.AddressLists.Values.OrderBy(l => l.At).Select(l =>
        {
            var status = environment.StatusOf(l.Id);
            return new AddressListView(l.Id, l.Name, l.Url, l.Purpose, l.At, l.By, status?.LoadedAt, status?.Entries ?? 0, status?.Error);
        })]);
}
