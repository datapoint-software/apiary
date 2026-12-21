using Datapoint.Mediator;

namespace Datapoint.Apiary.Management.Protection;

public sealed class ListSecurityEventsHandler(IProtectionEnvironment environment) : IQueryHandler<ListSecurityEvents, IReadOnlyList<SecurityEventView>>
{
    public const int MaximumEvents = 500;

    public async ValueTask<IReadOnlyList<SecurityEventView>> HandleAsync(ListSecurityEvents query, CancellationToken cancellationToken = default)
    {
        var events = await environment.EventsAsync(cancellationToken);
        return [.. events
            .Where(e => query.Outcome is null || string.Equals(e.Outcome, query.Outcome, StringComparison.OrdinalIgnoreCase))
            .Where(e => query.Reason is null || string.Equals(e.Reason, query.Reason, StringComparison.Ordinal))
            .Where(e => query.RouteId is null || e.RouteId == query.RouteId)
            .Where(e => query.Address is null || string.Equals(e.Address, query.Address.Trim(), StringComparison.OrdinalIgnoreCase))
            .Where(e => query.Reference is null || string.Equals(e.Reference, query.Reference.Trim(), StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(e => e.LastAt)
            .Take(MaximumEvents)];
    }
}
