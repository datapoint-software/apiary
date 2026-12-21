using System.ComponentModel;
using Datapoint.Apiary.Cluster.Users;
using Datapoint.Apiary.Management.Authorization;
using Datapoint.Mediator;

namespace Datapoint.Apiary.Management.Protection;

[Action("protection.remove-address-list", "Removes an address list; every replica stops using it.")]
[Api]
[ModelContextProtocol]
[RequiresRole(Role.Administrator)]
public sealed record RemoveAddressList([property: Description("The list's id, from protection.list-address-lists.")] Guid Id) : ICommand;
