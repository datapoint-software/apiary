using Datapoint.Apiary.Cluster.Protection;
using Datapoint.Apiary.Management.Errors;
using Datapoint.Apiary.Management.Transactions;
using Datapoint.Mediator;
using Datapoint.Mediator.Authorization;

namespace Datapoint.Apiary.Management.Protection;

public sealed class ProtectionScopeHandler(StateTransaction transaction, TimeProvider time, IPrincipalAccessor principals)
    : ICommandHandler<SetProjectProtection>, ICommandHandler<SetRouteProtection>, ICommandHandler<StartAttack>, ICommandHandler<EndAttack>
{
    public ValueTask HandleAsync(SetProjectProtection command, CancellationToken cancellationToken = default) =>
        Project(command.ProjectId, p => p with { Level = command.Level, Mode = command.Mode });

    public ValueTask HandleAsync(SetRouteProtection command, CancellationToken cancellationToken = default) =>
        RouteProtectionChanges.Change(transaction, command.RouteId, p => p with { Level = command.Level, Mode = command.Mode });

    public ValueTask HandleAsync(StartAttack command, CancellationToken cancellationToken = default)
    {
        var now = time.GetUtcNow();
        var attack = new UnderAttack(now, now.AddHours(command.Hours), principals.Principal?.Identity?.Name);
        return command.Scope is ProtectionScope.Project
            ? Project(command.Id, p => p with { Attack = attack })
            : RouteProtectionChanges.Change(transaction, command.Id, p => p with { Attack = attack });
    }

    public ValueTask HandleAsync(EndAttack command, CancellationToken cancellationToken = default) =>
        command.Scope is ProtectionScope.Project
            ? Project(command.Id, p => p with { Attack = null })
            : RouteProtectionChanges.Change(transaction, command.Id, p => p with { Attack = null });

    private ValueTask Project(Guid projectId, Func<ScopeProtection, ScopeProtection> change)
    {
        if (!transaction.State.Projects.TryGetValue(projectId, out var project))
        {
            throw ActionFailedException.NotFound(ErrorCodes.ProjectNotFound);
        }

        transaction.Record(new ProjectProtectionSaved(project.Id, change(project.Protection ?? ScopeProtection.Inherited)));
        transaction.Affects(project.Id, project.Id);
        return ValueTask.CompletedTask;
    }
}
