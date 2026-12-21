using Datapoint.Apiary.Proxy.RateLimits;

namespace Datapoint.Apiary.Proxy.Protection;

public sealed class ProtectionCounters(TimeProvider time)
{
    public ClientRateLimiter Limits { get; } = new(time);

    public ConcurrencyTable Requests { get; } = new();

    public ConcurrencyTable Connections { get; } = new();
}
