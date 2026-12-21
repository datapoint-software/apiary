using Datapoint.Apiary.Cluster.Protection;
using Datapoint.Apiary.Management.Transactions;
using Datapoint.Mediator;
using Datapoint.Mediator.Authorization;

namespace Datapoint.Apiary.Management.Protection;

public sealed class AddProtectionExemptionHandler(StateTransaction transaction, TimeProvider time, IPrincipalAccessor principals)
    : ICommandHandler<AddProtectionExemption, Guid>, ICommandHandler<RemoveProtectionExemption>
{
    public async ValueTask<Guid> HandleAsync(AddProtectionExemption command, CancellationToken cancellationToken = default)
    {
        var now = time.GetUtcNow();
        var exemption = new ProtectionExemption(
            Guid.CreateVersion7(now),
            command.Kind,
            command.Kind is ExceptionKind.Path ? command.Path!.Trim() : null,
            command.Kind is ExceptionKind.Addresses ? [.. command.Addresses!.Select(a => a.Trim())] : null,
            command.Skip.Trim(),
            command.Note.Trim(),
            now,
            principals.Principal?.Identity?.Name);
        await RouteProtectionChanges.Change(transaction, command.RouteId, p => p with { Exceptions = p.Exceptions.Add(exemption) });
        return exemption.Id;
    }

    public ValueTask HandleAsync(RemoveProtectionExemption command, CancellationToken cancellationToken = default)
    {
        if (transaction.State.Routes.GetValueOrDefault(command.RouteId)?.Protection?.Exceptions.Any(e => e.Id == command.ExceptionId) != true)
        {
            throw Errors.ActionFailedException.NotFound(Errors.ErrorCodes.ProtectionExceptionNotFound);
        }

        return RouteProtectionChanges.Change(transaction, command.RouteId, p => p with { Exceptions = p.Exceptions.RemoveAll(e => e.Id == command.ExceptionId) });
    }
}
