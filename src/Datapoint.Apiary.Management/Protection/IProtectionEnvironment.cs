using Datapoint.Apiary.Cluster.Protection;

namespace Datapoint.Apiary.Management.Protection;

public interface IProtectionEnvironment
{
    bool HasCountryFile { get; }

    UnderAttack? ReplicaAttack { get; }

    AddressListStatusView? StatusOf(Guid listId);

    ValueTask<IReadOnlyList<SecurityEventView>> EventsAsync(CancellationToken cancellationToken);
}
