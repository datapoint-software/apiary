using Datapoint.Apiary.Cluster.Users;
using Datapoint.Apiary.Management.Authorization;
using Datapoint.Mediator;

namespace Datapoint.Apiary.Management.Protection;

[Action("protection.list-address-lists", "Lists address lists downloaded from URLs: what each is for (flag, block or datacenter networks), and when this replica last loaded it, how many networks it holds, or why the last download failed.")]
[Api]
[ModelContextProtocol]
[RequiresRole(Role.Viewer)]
public sealed record ListAddressLists : IQuery<IReadOnlyList<AddressListView>>;
