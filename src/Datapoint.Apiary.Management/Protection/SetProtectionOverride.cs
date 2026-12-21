using System.ComponentModel;
using Datapoint.Apiary.Cluster.Users;
using Datapoint.Apiary.Management.Authorization;
using Datapoint.Mediator;

namespace Datapoint.Apiary.Management.Protection;

[Action("protection.set-override", "Turns one protection on or off on one HTTP route over what its level says, or back to following the level. Ids are in protection.get-route, such as cookies, frames, scripted or rate.")]
[Api]
[ModelContextProtocol]
[RequiresRole(Role.Operator)]
public sealed record SetProtectionOverride(
    [property: Description("The route's id.")] Guid RouteId,
    [property: Description("The protection's id, from protection.get-route.")] string Protection,
    [property: Description("True turns it on, false off, null follows the level again.")] bool? On,
    [property: Description("Why, such as \"The app sets its own cookie flags\". At most 200 characters.")] string? Note = null)
    : ICommand;
