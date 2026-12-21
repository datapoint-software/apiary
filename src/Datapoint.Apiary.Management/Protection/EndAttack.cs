using System.ComponentModel;
using Datapoint.Apiary.Cluster.Users;
using Datapoint.Apiary.Management.Authorization;
using Datapoint.Mediator;

namespace Datapoint.Apiary.Management.Protection;

[Action("protection.end-attack", "Ends Under attack for one project or route before its time.")]
[Api]
[ModelContextProtocol]
[RequiresRole(Role.Operator)]
public sealed record EndAttack(
    [property: Description("Project or Route.")] ProtectionScope Scope,
    [property: Description("The project's or route's id.")] Guid Id)
    : ICommand;
