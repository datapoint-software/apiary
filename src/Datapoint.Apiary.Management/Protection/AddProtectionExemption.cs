using System.ComponentModel;
using Datapoint.Apiary.Cluster.Protection;
using Datapoint.Apiary.Cluster.Users;
using Datapoint.Apiary.Management.Authorization;
using Datapoint.Mediator;

namespace Datapoint.Apiary.Management.Protection;

[Action("protection.add-exception", "Lets an HTTP route skip one protection, one rule or all of them for a path prefix or for some addresses, such as an uptime monitor or a penetration test. Prefer the narrowest exception that works.")]
[Api]
[ModelContextProtocol]
[RequiresRole(Role.Operator)]
public sealed record AddProtectionExemption(
    [property: Description("The route's id.")] Guid RouteId,
    [property: Description("Path or Addresses.")] ExceptionKind Kind,
    [property: Description("What to skip: a protection id, rule:<rule id>, or all.")] string Skip,
    [property: Description("Why, such as \"Uptime monitor\". Required, at most 200 characters.")] string Note,
    [property: Description("For Path: the path prefix, starting with /.")] string? Path = null,
    [property: Description("For Addresses: up to 100 addresses or ranges.")] IReadOnlyList<string>? Addresses = null)
    : ICommand<Guid>;
