using System.ComponentModel;
using Datapoint.Apiary.Cluster.Users;
using Datapoint.Apiary.Management.Authorization;
using Datapoint.Mediator;

namespace Datapoint.Apiary.Management.Protection;

[Action("protection.get-route", "Reads one HTTP route's protection: its effective level and mode and where each comes from (cluster, project or route), whether it is under attack, every single protection and whether it is on, exceptions, and extras such as countries, sign-in first and client certificates.")]
[Api]
[ModelContextProtocol]
[RequiresRole(Role.Viewer)]
public sealed record GetRouteProtection([property: Description("The route's id.")] Guid RouteId) : IQuery<RouteProtectionView>;
