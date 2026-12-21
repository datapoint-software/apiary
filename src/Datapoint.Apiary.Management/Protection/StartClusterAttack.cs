using System.ComponentModel;
using Datapoint.Apiary.Cluster.Users;
using Datapoint.Apiary.Management.Authorization;
using Datapoint.Mediator;

namespace Datapoint.Apiary.Management.Protection;

[Action("protection.start-cluster-attack", "Turns on Under attack for every route that isn't Off: Strict, plus a challenge page for browsers, datacenter networks blocked and tighter limits per address. It ends by itself. Use it during an attack, not as a default.")]
[Api]
[ModelContextProtocol]
[RequiresRole(Role.Administrator)]
public sealed record StartClusterAttack([property: Description("How long, in hours: 1, 6 or 24. It ends by itself.")] int Hours) : ICommand;
