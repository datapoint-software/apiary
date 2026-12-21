namespace Datapoint.Apiary.Management.Protection;

public sealed record ProtectionStats(
    long Blocked,
    long WouldBlock,
    int Addresses,
    int Bans,
    IReadOnlyDictionary<Guid, long> WouldBlockByRoute,
    IReadOnlyDictionary<string, long> MatchesByReason)
{
    public static ProtectionStats Of(IReadOnlyList<SecurityEventView> events, int bans)
    {
        long blocked = 0, wouldBlock = 0;
        var addresses = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var byRoute = new Dictionary<Guid, long>();
        var byReason = new Dictionary<string, long>(StringComparer.Ordinal);
        foreach (var e in events)
        {
            byReason[e.Reason] = byReason.GetValueOrDefault(e.Reason) + e.Count;
            if (e.Outcome is "allowed")
            {
                continue;
            }

            addresses.Add(e.Address);
            if (e.Outcome is "wouldBlock")
            {
                wouldBlock += e.Count;
                AddRoute(byRoute, e);
                continue;
            }

            blocked += e.Outcome is "blocked" or "banned" or "challenged" ? e.Count : 0;
        }

        return new(blocked, wouldBlock, addresses.Count, bans, byRoute, byReason);
    }

    private static void AddRoute(Dictionary<Guid, long> byRoute, SecurityEventView e)
    {
        if (e.RouteId is not { } routeId)
        {
            return;
        }

        byRoute[routeId] = byRoute.GetValueOrDefault(routeId) + e.Count;
    }
}
