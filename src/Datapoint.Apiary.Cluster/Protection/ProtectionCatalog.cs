using System.Collections.Frozen;

namespace Datapoint.Apiary.Cluster.Protection;

public static class ProtectionCatalog
{
    public const string Fingerprints = "fingerprints";
    public const string Headers = "headers";
    public const string Frames = "frames";
    public const string CrossOrigin = "coop";
    public const string Cookies = "cookies";
    public const string Errors = "errors";
    public const string Files = "files";
    public const string Methods = "methods";
    public const string StandardMethods = "stdMethods";
    public const string Http10 = "http10";
    public const string Tools = "tools";
    public const string Scanners = "scanners";
    public const string Logins = "logins";
    public const string Rate = "rate";
    public const string Concurrency = "concurrency";
    public const string Scripted = "scripted";
    public const string FakeBots = "fakebots";
    public const string AiCrawlers = "aicrawlers";
    public const string Fingerprint = "ja4";
    public const string Challenge = "challenge";
    public const string Datacenter = "datacenter";
    public const string Signatures = "signatures";
    public const string Injection = "injection";

    private static readonly FrozenDictionary<string, AppliedLevel> s_lowest = new Dictionary<string, AppliedLevel>(StringComparer.Ordinal)
    {
        [Fingerprints] = AppliedLevel.Basic,
        [Headers] = AppliedLevel.Standard,
        [Frames] = AppliedLevel.Strict,
        [CrossOrigin] = AppliedLevel.Strict,
        [Cookies] = AppliedLevel.Strict,
        [Errors] = AppliedLevel.Strict,
        [Files] = AppliedLevel.Basic,
        [Methods] = AppliedLevel.Basic,
        [StandardMethods] = AppliedLevel.Strict,
        [Http10] = AppliedLevel.Strict,
        [Tools] = AppliedLevel.Basic,
        [Scanners] = AppliedLevel.Standard,
        [Logins] = AppliedLevel.Standard,
        [Rate] = AppliedLevel.Strict,
        [Concurrency] = AppliedLevel.Strict,
        [Scripted] = AppliedLevel.Strict,
        [FakeBots] = AppliedLevel.Strict,
        [AiCrawlers] = AppliedLevel.Strict,
        [Fingerprint] = AppliedLevel.Strict,
        [Challenge] = AppliedLevel.UnderAttack,
        [Datacenter] = AppliedLevel.UnderAttack,
        [Signatures] = AppliedLevel.Basic,
        [Injection] = AppliedLevel.Strict,
    }.ToFrozenDictionary(StringComparer.Ordinal);

    public static IEnumerable<string> All => s_lowest.Keys;

    public static bool IsKnown(string id) => s_lowest.ContainsKey(id);

    public static bool OnAt(string id, AppliedLevel level) => s_lowest.TryGetValue(id, out var lowest) && level >= lowest;

    public static int RequestsPerMinute(AppliedLevel level) => level is AppliedLevel.UnderAttack ? 120 : 600;

    public static int ConcurrentRequests(AppliedLevel level) => level is AppliedLevel.UnderAttack ? 10 : 20;
}
