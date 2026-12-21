using System.ComponentModel;
using Datapoint.Apiary.Cluster.Protection;
using Datapoint.Apiary.Cluster.Users;
using Datapoint.Apiary.Management.Authorization;
using Datapoint.Mediator;

namespace Datapoint.Apiary.Management.Protection;

[Action("protection.set-route", "Sets an HTTP route's own protection level and mode. Null follows its project. Off stops checking the route's requests, apart from the deny list, bans and extras: it is audited and flagged. Prefer an exception for one false positive.")]
[Api]
[ModelContextProtocol]
[RequiresRole(Role.Operator)]
public sealed record SetRouteProtection(
    [property: Description("The route's id.")] Guid RouteId,
    [property: Description("Off, Basic, Standard or Strict, or null to follow the project.")] ProtectionLevel? Level,
    [property: Description("Enforce or Monitor, or null to follow the project.")] ProtectionMode? Mode = null)
    : ICommand;
