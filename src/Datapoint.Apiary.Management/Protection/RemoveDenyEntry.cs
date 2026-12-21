using System.ComponentModel;
using Datapoint.Apiary.Cluster.Users;
using Datapoint.Apiary.Management.Authorization;
using Datapoint.Mediator;

namespace Datapoint.Apiary.Management.Protection;

[Action("protection.remove-deny", "Removes an address or range from the deny list.")]
[Api]
[ModelContextProtocol]
[RequiresRole(Role.Administrator)]
public sealed record RemoveDenyEntry([property: Description("The entry's id, from protection.list-deny.")] Guid Id) : ICommand;
