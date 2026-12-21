using System.ComponentModel;
using Datapoint.Apiary.Cluster.Users;
using Datapoint.Apiary.Management.Authorization;
using Datapoint.Mediator;

namespace Datapoint.Apiary.Management.Protection;

[Action("protection.ban", "Bans an address, a /24 or an IPv6 /64 on every route for some hours. Banned visitors get a short blocked page. Bans on shared networks, such as offices or mobile carriers, block everyone behind them.")]
[Api]
[ModelContextProtocol]
[RequiresRole(Role.Operator)]
public sealed record AddBan(
    [property: Description("An IPv4 address, an IPv4 /24 such as 203.0.113.0/24, or an IPv6 /64 such as 2001:db8::/64.")] string Network,
    [property: Description("Why. Required, at most 200 characters.")] string Note,
    [property: Description("How long, in hours, 1 to 720.")] int Hours)
    : ICommand;
