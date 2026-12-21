using Datapoint.Apiary.Cluster.Users;
using Datapoint.Apiary.Management.Authorization;
using Datapoint.Mediator;

namespace Datapoint.Apiary.Management.Protection;

[Action("protection.end-cluster-attack", "Ends Under attack for the whole cluster before its time.")]
[Api]
[ModelContextProtocol]
[RequiresRole(Role.Administrator)]
public sealed record EndClusterAttack : ICommand;
