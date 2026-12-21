using Datapoint.Apiary.Cluster.Protection;
using Datapoint.Apiary.Management.Errors;
using Datapoint.Apiary.Management.Transactions;
using Datapoint.Mediator;
using Datapoint.Mediator.Authorization;

namespace Datapoint.Apiary.Management.Protection;

public sealed class AddressListHandler(StateTransaction transaction, TimeProvider time, IPrincipalAccessor principals)
    : ICommandHandler<AddAddressList, Guid>, ICommandHandler<RemoveAddressList>
{
    public ValueTask<Guid> HandleAsync(AddAddressList command, CancellationToken cancellationToken = default)
    {
        var now = time.GetUtcNow();
        var list = new AddressList(Guid.CreateVersion7(now), command.Name.Trim(), command.Url.Trim(), command.Purpose, now, principals.Principal?.Identity?.Name);
        transaction.Record(new AddressListSaved(list));
        transaction.AffectsName(list.Name);
        return new(list.Id);
    }

    public ValueTask HandleAsync(RemoveAddressList command, CancellationToken cancellationToken = default)
    {
        if (!transaction.State.AddressLists.TryGetValue(command.Id, out var list))
        {
            throw ActionFailedException.NotFound(ErrorCodes.ProtectionListNotFound);
        }

        transaction.Record(new AddressListRemoved(list.Id));
        transaction.AffectsName(list.Name);
        return ValueTask.CompletedTask;
    }
}
