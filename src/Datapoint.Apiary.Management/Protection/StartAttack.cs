using System.ComponentModel;
using Datapoint.Apiary.Cluster.Users;
using Datapoint.Apiary.Management.Authorization;
using Datapoint.Mediator;

namespace Datapoint.Apiary.Management.Protection;

[Action("protection.start-attack", "Turns on Under attack for one project or one route: Strict, plus a challenge page for browsers, datacenter networks blocked and tighter limits per address. It ends by itself and doesn't raise routes set to Off.")]
[Api]
[ModelContextProtocol]
[RequiresRole(Role.Operator)]
public sealed record StartAttack(
    [property: Description("Project or Route.")] ProtectionScope Scope,
    [property: Description("The project's or route's id.")] Guid Id,
    [property: Description("How long, in hours: 1, 6 or 24. It ends by itself.")] int Hours)
    : ICommand;
