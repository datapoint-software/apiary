using Datapoint.Apiary.Cluster.Protection;
using Datapoint.Apiary.Cluster.Users;
using Datapoint.Apiary.Management.Authorization;
using Datapoint.Mediator;

namespace Datapoint.Apiary.Management.Protection;

[Action("protection.list-bans", "Lists the addresses and networks banned now on every route: why (scanners, logins, a rule, or manual), the route that caught them, how many times within a day, and when each ban ends.")]
[Api]
[ModelContextProtocol]
[RequiresRole(Role.Viewer)]
public sealed record ListBans : IQuery<IReadOnlyList<Ban>>;
