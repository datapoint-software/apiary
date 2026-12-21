using System.ComponentModel;
using Datapoint.Apiary.Cluster.Protection;
using Datapoint.Apiary.Cluster.Users;
using Datapoint.Apiary.Management.Authorization;
using Datapoint.Mediator;

namespace Datapoint.Apiary.Management.Protection;

[Action("protection.set-cluster", "Sets the protection level and mode every project and route follows unless it sets its own. Off stops checking requests on routes that follow the cluster; Monitor logs what would be blocked without blocking it. Turning protection on after an upgrade is setting the mode to Enforce.")]
[Api]
[ModelContextProtocol]
[RequiresRole(Role.Administrator)]
public sealed record SetClusterProtection(
    [property: Description("Off, Basic, Standard or Strict. Standard is the default and never blocks real visitors; Strict blocks scripted clients and suits sites only browsers visit.")] ProtectionLevel Level,
    [property: Description("Enforce blocks; Monitor only logs what would be blocked.")] ProtectionMode Mode)
    : ICommand;
