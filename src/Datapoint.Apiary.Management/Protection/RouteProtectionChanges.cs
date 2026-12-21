using Datapoint.Apiary.Cluster.Protection;
using Datapoint.Apiary.Management.Errors;
using Datapoint.Apiary.Management.Transactions;

namespace Datapoint.Apiary.Management.Protection;

public static class RouteProtectionChanges
{
    public static ValueTask Change(StateTransaction transaction, Guid routeId, Func<RouteProtection, RouteProtection> change)
    {
        if (!transaction.State.Routes.TryGetValue(routeId, out var route))
        {
            throw ActionFailedException.NotFound(ErrorCodes.RouteNotFound);
        }

        transaction.Record(new RouteProtectionSaved(route.Id, change(route.Protection ?? RouteProtection.Inherited)));
        transaction.Affects(route.Id, route.ProjectId);
        return ValueTask.CompletedTask;
    }
}
