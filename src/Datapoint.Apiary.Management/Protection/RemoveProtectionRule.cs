using System.ComponentModel;
using Datapoint.Apiary.Cluster.Users;
using Datapoint.Apiary.Management.Authorization;
using Datapoint.Mediator;

namespace Datapoint.Apiary.Management.Protection;

[Action("protection.remove-rule", "Removes a protection rule.")]
[Api]
[ModelContextProtocol]
[RequiresRole(Role.Administrator)]
public sealed record RemoveProtectionRule([property: Description("The rule's id, from protection.list-rules.")] Guid Id) : ICommand;
