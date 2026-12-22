using Datapoint.Apiary.Cluster.Protection;
using Datapoint.Apiary.Management.Protection;

namespace Datapoint.Apiary.Management.Tests.Fakes;

public sealed class FakeProtectionEnvironment(params SecurityEventView[] events) : IProtectionEnvironment
{
    public bool HasCountryFile { get; init; }

    public UnderAttack? ReplicaAttack => null;

    public AddressListStatusView? StatusOf(Guid listId) => null;

    public ValueTask<IReadOnlyList<SecurityEventView>> EventsAsync(CancellationToken cancellationToken) => new(events);
}
