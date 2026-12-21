using Datapoint.Apiary.Cluster.Users;
using Datapoint.Apiary.Management.Authorization;
using Datapoint.Mediator;

namespace Datapoint.Apiary.Management.Protection;

[Action("protection.get", "Reads protection for the whole cluster: the cluster's level and mode (enforce or monitor), whether it is under attack, connection limits and TLS versions, when an upgrade put it in monitor mode, each project's own level, and every route's effective level and where it comes from.")]
[Api]
[ModelContextProtocol]
[RequiresRole(Role.Viewer)]
public sealed record GetProtection : IQuery<ProtectionView>;
