using System.ComponentModel;
using Datapoint.Apiary.Cluster.Protection;
using Datapoint.Apiary.Cluster.Users;
using Datapoint.Apiary.Management.Authorization;
using Datapoint.Mediator;

namespace Datapoint.Apiary.Management.Protection;

[Action("protection.set-project", "Sets a project's own protection level and mode, which its routes follow unless they set their own. Null follows the cluster. Off stops checking requests on routes that follow the project: it is audited and flagged.")]
[Api]
[ModelContextProtocol]
[RequiresRole(Role.Operator)]
public sealed record SetProjectProtection(
    [property: Description("The project's id.")] Guid ProjectId,
    [property: Description("Off, Basic, Standard or Strict, or null to follow the cluster.")] ProtectionLevel? Level,
    [property: Description("Enforce or Monitor, or null to follow the cluster.")] ProtectionMode? Mode = null)
    : ICommand;
