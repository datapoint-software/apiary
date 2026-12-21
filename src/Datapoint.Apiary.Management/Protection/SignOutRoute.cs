using System.ComponentModel;
using Datapoint.Apiary.Cluster.Users;
using Datapoint.Apiary.Management.Authorization;
using Datapoint.Mediator;

namespace Datapoint.Apiary.Management.Protection;

[Action("protection.sign-out-route", "Signs everyone out of a route that asks visitors to sign in first, by replacing its cookie key. They sign in again on their next page; requests that aren't pages get a 401 until then.")]
[Api]
[ModelContextProtocol]
[RequiresRole(Role.Operator)]
public sealed record SignOutRoute([property: Description("The route's id.")] Guid RouteId) : ICommand;
