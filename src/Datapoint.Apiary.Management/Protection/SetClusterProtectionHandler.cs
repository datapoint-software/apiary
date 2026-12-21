using Datapoint.Apiary.Cluster.Protection;
using Datapoint.Apiary.Management.Transactions;
using Datapoint.Mediator;

namespace Datapoint.Apiary.Management.Protection;

public sealed class SetClusterProtectionHandler(StateTransaction transaction, TimeProvider time, Datapoint.Mediator.Authorization.IPrincipalAccessor principals)
    : ICommandHandler<SetClusterProtection>, ICommandHandler<SetConnectionProtection>, ICommandHandler<StartClusterAttack>, ICommandHandler<EndClusterAttack>
{
    public ValueTask HandleAsync(SetClusterProtection command, CancellationToken cancellationToken = default) =>
        Save(p => p with { Level = command.Level, Mode = command.Mode }, "cluster");

    public ValueTask HandleAsync(SetConnectionProtection command, CancellationToken cancellationToken = default) => Save(
        p => p with
        {
            Limits = new ConnectionLimits(command.HeaderTimeoutSeconds, command.MinimumBytesPerSecond, command.ConnectionsPerAddress, command.StreamsPerConnection, command.HeaderKilobytes),
            Tls = command.Tls,
            UnknownHosts = command.UnknownHosts,
        },
        "connections");

    public ValueTask HandleAsync(StartClusterAttack command, CancellationToken cancellationToken = default)
    {
        var now = time.GetUtcNow();
        return Save(p => p with { Attack = new UnderAttack(now, now.AddHours(command.Hours), principals.Principal?.Identity?.Name) }, "cluster");
    }

    public ValueTask HandleAsync(EndClusterAttack command, CancellationToken cancellationToken = default) => Save(p => p with { Attack = null }, "cluster");

    private ValueTask Save(Func<ClusterProtection, ClusterProtection> change, string name)
    {
        transaction.Record(new ClusterProtectionSaved(change(ProtectionResolver.ClusterOf(transaction.State))));
        transaction.AffectsName(name);
        return ValueTask.CompletedTask;
    }
}
