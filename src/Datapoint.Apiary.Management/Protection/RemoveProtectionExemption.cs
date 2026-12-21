using System.ComponentModel;
using Datapoint.Apiary.Cluster.Users;
using Datapoint.Apiary.Management.Authorization;
using Datapoint.Mediator;

namespace Datapoint.Apiary.Management.Protection;

[Action("protection.remove-exception", "Removes an exception from an HTTP route, so what it skipped is checked again.")]
[Api]
[ModelContextProtocol]
[RequiresRole(Role.Operator)]
public sealed record RemoveProtectionExemption(
    [property: Description("The route's id.")] Guid RouteId,
    [property: Description("The exception's id, from protection.get-route.")] Guid ExceptionId)
    : ICommand;
