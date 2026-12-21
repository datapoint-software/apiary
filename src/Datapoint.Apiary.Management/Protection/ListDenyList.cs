using Datapoint.Apiary.Cluster.Protection;
using Datapoint.Apiary.Cluster.Users;
using Datapoint.Apiary.Management.Authorization;
using Datapoint.Mediator;

namespace Datapoint.Apiary.Management.Protection;

[Action("protection.list-deny", "Lists the deny list: addresses and ranges refused on every route, even routes with protection off, with why and until when.")]
[Api]
[ModelContextProtocol]
[RequiresRole(Role.Viewer)]
public sealed record ListDenyList : IQuery<IReadOnlyList<DenyEntry>>;
