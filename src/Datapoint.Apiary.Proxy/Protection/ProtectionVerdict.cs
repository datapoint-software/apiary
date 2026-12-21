using Microsoft.AspNetCore.Http;

namespace Datapoint.Apiary.Proxy.Protection;

public readonly record struct ProtectionVerdict(IResult? Block, RoutePlan? Plan, int Slot)
{
    public static ProtectionVerdict Pass { get; } = new(null, null, -1);

    public bool NeedsAfter => Plan is { Watches: true } || Slot >= 0 || Plan?.Extras.Json is not null;
}
