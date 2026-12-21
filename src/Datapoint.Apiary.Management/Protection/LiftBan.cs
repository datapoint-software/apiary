using System.ComponentModel;
using Datapoint.Apiary.Cluster.Users;
using Datapoint.Apiary.Management.Authorization;
using Datapoint.Mediator;

namespace Datapoint.Apiary.Management.Protection;

[Action("protection.lift-ban", "Lifts a ban before it ends, on every replica.")]
[Api]
[ModelContextProtocol]
[RequiresRole(Role.Operator)]
public sealed record LiftBan([property: Description("The banned network, as protection.list-bans gives it.")] string Network) : ICommand;
