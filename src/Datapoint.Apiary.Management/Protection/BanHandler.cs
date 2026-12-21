using Datapoint.Apiary.Cluster.Protection;
using Datapoint.Apiary.Management.Errors;
using Datapoint.Apiary.Management.Transactions;
using Datapoint.Mediator;
using Datapoint.Mediator.Authorization;

namespace Datapoint.Apiary.Management.Protection;

public sealed class BanHandler(StateTransaction transaction, TimeProvider time, IPrincipalAccessor principals) : ICommandHandler<AddBan>, ICommandHandler<LiftBan>
{
    public ValueTask HandleAsync(AddBan command, CancellationToken cancellationToken = default)
    {
        var now = time.GetUtcNow();
        var network = command.Network.Trim();
        transaction.Record(new BansAdded([new Ban(network, Ban.Manual, null, 1, now, now.AddHours(command.Hours), principals.Principal?.Identity?.Name, ProtectionLimits.Note(command.Note))]));
        transaction.AffectsName(network);
        return ValueTask.CompletedTask;
    }

    public ValueTask HandleAsync(LiftBan command, CancellationToken cancellationToken = default)
    {
        var network = command.Network.Trim();
        if (!transaction.State.Bans.ContainsKey(network))
        {
            throw ActionFailedException.NotFound(ErrorCodes.ProtectionBanNotFound);
        }

        transaction.Record(new BanLifted(network));
        transaction.AffectsName(network);
        return ValueTask.CompletedTask;
    }
}
