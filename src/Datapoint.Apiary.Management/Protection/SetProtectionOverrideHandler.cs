using Datapoint.Apiary.Cluster.Protection;
using Datapoint.Apiary.Management.Transactions;
using Datapoint.Mediator;

namespace Datapoint.Apiary.Management.Protection;

public sealed class SetProtectionOverrideHandler(StateTransaction transaction) : ICommandHandler<SetProtectionOverride>
{
    public ValueTask HandleAsync(SetProtectionOverride command, CancellationToken cancellationToken = default) =>
        RouteProtectionChanges.Change(transaction, command.RouteId, p => p with
        {
            Overrides = command.On is { } on
                ? p.Overrides.SetItem(command.Protection, new ProtectionOverride(on, ProtectionLimits.Note(command.Note)))
                : p.Overrides.Remove(command.Protection),
        });
}
