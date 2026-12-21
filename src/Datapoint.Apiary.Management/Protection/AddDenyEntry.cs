using System.ComponentModel;
using Datapoint.Apiary.Cluster.Users;
using Datapoint.Apiary.Management.Authorization;
using Datapoint.Mediator;

namespace Datapoint.Apiary.Management.Protection;

[Action("protection.add-deny", "Refuses an address or range on every route, even routes with protection off, until an end date if given. Visitors get the blocked page. The admin port isn't affected.")]
[Api]
[ModelContextProtocol]
[RequiresRole(Role.Administrator)]
public sealed record AddDenyEntry(
    [property: Description("An address or a range, such as 203.0.113.0/24. 0.0.0.0/0 and ::/0 are refused.")] string Range,
    [property: Description("Why. Required, at most 200 characters.")] string Note,
    [property: Description("When to stop refusing it, or null to keep it.")] DateTimeOffset? Until = null)
    : ICommand<Guid>;
