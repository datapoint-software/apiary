using Datapoint.Apiary.Cluster.Protection;
using Datapoint.Apiary.Cluster.State;

namespace Datapoint.Apiary.Proxy.Protection;

public sealed class Banning(IClusterState cluster, PendingBans pending, TimeProvider time)
{
    private static readonly TimeSpan[] s_durations = [TimeSpan.FromMinutes(15), TimeSpan.FromHours(1), TimeSpan.FromHours(24)];

    public static TimeSpan DurationFor(int strikes) => s_durations[Math.Clamp(strikes, 1, s_durations.Length) - 1];

    public static Ban Next(Cluster.Protection.Ban? prior, string network, string reason, Guid? routeId, DateTimeOffset now)
    {
        var strikes = prior is { } previous && previous.Until > now - Ban.StrikeMemory ? Math.Min(previous.Strikes + 1, s_durations.Length) : 1;
        return new Cluster.Protection.Ban(network, reason, routeId, strikes, now, now + DurationFor(strikes));
    }

    public Cluster.Protection.Ban Add(string network, string reason, Guid? routeId)
    {
        var now = time.GetUtcNow();
        var prior = pending.Find(network) ?? cluster.Current.Bans.GetValueOrDefault(network);
        if (prior is { } active && active.IsActive(now))
        {
            return active;
        }

        var ban = Next(prior, network, reason, routeId, now);
        pending.Add(ban);
        return ban;
    }
}
