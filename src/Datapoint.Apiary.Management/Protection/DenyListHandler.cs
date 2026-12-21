using System.Net;
using Datapoint.Apiary.Cluster.Protection;
using Datapoint.Apiary.Management.Errors;
using Datapoint.Apiary.Management.Transactions;
using Datapoint.Mediator;
using Datapoint.Mediator.Authorization;

namespace Datapoint.Apiary.Management.Protection;

public sealed class DenyListHandler(StateTransaction transaction, TimeProvider time, IPrincipalAccessor principals)
    : ICommandHandler<AddDenyEntry, Guid>, ICommandHandler<RemoveDenyEntry>
{
    public ValueTask<Guid> HandleAsync(AddDenyEntry command, CancellationToken cancellationToken = default)
    {
        var now = time.GetUtcNow();
        var entry = new DenyEntry(Guid.CreateVersion7(now), Canonical(command.Range), command.Note.Trim(), now, principals.Principal?.Identity?.Name, command.Until);
        transaction.Record(new DenyEntrySaved(entry));
        transaction.AffectsName(entry.Range);
        return new(entry.Id);
    }

    public ValueTask HandleAsync(RemoveDenyEntry command, CancellationToken cancellationToken = default)
    {
        if (!transaction.State.DenyList.TryGetValue(command.Id, out var entry))
        {
            throw ActionFailedException.NotFound(ErrorCodes.ProtectionDenyNotFound);
        }

        transaction.Record(new DenyEntryRemoved(entry.Id));
        transaction.AffectsName(entry.Range);
        return ValueTask.CompletedTask;
    }

    public static string Canonical(string range)
    {
        var text = range.Trim();
        return IPNetwork.TryParse(text, out var network) ? network.ToString() : IPAddress.Parse(text).ToString();
    }
}
