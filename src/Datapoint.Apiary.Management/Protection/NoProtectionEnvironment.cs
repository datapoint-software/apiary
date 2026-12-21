using Datapoint.Apiary.Cluster.Protection;

namespace Datapoint.Apiary.Management.Protection;

public sealed class NoProtectionEnvironment : IProtectionEnvironment
{
    public bool HasCountryFile => false;

    public UnderAttack? ReplicaAttack => null;

    public AddressListStatusView? StatusOf(Guid listId) => null;

    public ValueTask<IReadOnlyList<SecurityEventView>> EventsAsync(CancellationToken cancellationToken) => new([]);
}
