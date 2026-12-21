using Datapoint.Apiary.Cluster.Protection;
using Datapoint.Apiary.Management.Errors;
using Datapoint.Apiary.Management.Transactions;
using Datapoint.Mediator;
using Datapoint.Mediator.Authorization;

namespace Datapoint.Apiary.Management.Protection;

public sealed class ProtectionRuleHandler(StateTransaction transaction, TimeProvider time, IPrincipalAccessor principals)
    : ICommandHandler<AddProtectionRule, Guid>, ICommandHandler<UpdateProtectionRule>, ICommandHandler<RemoveProtectionRule>
{
    public ValueTask<Guid> HandleAsync(AddProtectionRule command, CancellationToken cancellationToken = default)
    {
        var id = Guid.CreateVersion7(time.GetUtcNow());
        Save(id, command);
        return new(id);
    }

    public ValueTask HandleAsync(UpdateProtectionRule command, CancellationToken cancellationToken = default)
    {
        if (!transaction.State.ProtectionRules.ContainsKey(command.Id))
        {
            throw ActionFailedException.NotFound(ErrorCodes.ProtectionRuleNotFound);
        }

        Save(command.Id, command);
        return ValueTask.CompletedTask;
    }

    public ValueTask HandleAsync(RemoveProtectionRule command, CancellationToken cancellationToken = default)
    {
        if (!transaction.State.ProtectionRules.TryGetValue(command.Id, out var rule))
        {
            throw ActionFailedException.NotFound(ErrorCodes.ProtectionRuleNotFound);
        }

        transaction.Record(new ProtectionRuleRemoved(rule.Id));
        transaction.AffectsName(rule.Name);
        return ValueTask.CompletedTask;
    }

    private void Save(Guid id, IProtectionRuleFields fields)
    {
        var rule = new ProtectionRule(
            id,
            fields.Name.Trim(),
            fields.ProjectId,
            string.IsNullOrWhiteSpace(fields.Method) ? null : fields.Method.Trim().ToUpperInvariant(),
            fields.PathMode,
            fields.Path.Trim(),
            string.IsNullOrWhiteSpace(fields.Header) ? null : fields.Header.Trim(),
            string.IsNullOrWhiteSpace(fields.Header) ? null : fields.HeaderValue?.Trim(),
            fields.Action,
            fields.Monitor,
            fields.Until,
            time.GetUtcNow(),
            principals.Principal?.Identity?.Name);
        transaction.Record(new ProtectionRuleSaved(rule));
        transaction.AffectsName(rule.Name);
        if (rule.ProjectId is not { } projectId)
        {
            return;
        }

        transaction.Affects(rule.Id, projectId);
    }
}
