using System.Collections.Immutable;
using Datapoint.Apiary.Cluster.State;

namespace Datapoint.Apiary.Cluster.Protection;

[StateSchema(6)]
public sealed record BansAdded(IReadOnlyList<Ban> Bans) : IStateChange
{
    public ApiaryState Apply(ApiaryState state)
    {
        if (Bans.Count == 0)
        {
            return state;
        }

        var builder = state.Bans.ToBuilder();
        foreach (var ban in Bans)
        {
            builder[ban.Network] = builder.TryGetValue(ban.Network, out var existing) ? Merged(existing, ban) : ban;
        }

        var now = Bans.Max(b => b.At);
        var forgotten = builder.Values.Where(b => b.Until < now - Ban.StrikeMemory).Select(b => b.Network).ToList();
        builder.RemoveRange(forgotten);
        return state with { Bans = Capped(builder.ToImmutable()) };
    }

    private static Ban Merged(Ban existing, Ban added) =>
        added.Until > existing.Until ? added with { Strikes = Math.Max(added.Strikes, existing.Strikes) } : existing;

    private static ImmutableDictionary<string, Ban> Capped(ImmutableDictionary<string, Ban> bans) =>
        bans.Count <= Ban.MaximumBans
            ? bans
            : bans.RemoveRange(bans.Values.OrderBy(b => b.Until).Take(bans.Count - Ban.MaximumBans).Select(b => b.Network));
}
