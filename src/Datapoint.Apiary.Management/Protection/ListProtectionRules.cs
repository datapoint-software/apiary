using Datapoint.Apiary.Cluster.Protection;
using Datapoint.Apiary.Cluster.Users;
using Datapoint.Apiary.Management.Authorization;
using Datapoint.Mediator;

namespace Datapoint.Apiary.Management.Protection;

[Action("protection.list-rules", "Lists protection rules: conditions on the method, path and a header that block, ban or challenge requests, for the whole cluster or one project, with whether each only logs and when it ends.")]
[Api]
[ModelContextProtocol]
[RequiresRole(Role.Viewer)]
public sealed record ListProtectionRules : IQuery<IReadOnlyList<ProtectionRule>>;
