using Datapoint.Apiary.Cluster.Protection;

namespace Datapoint.Apiary.Proxy.Protection;

public static class CheckIds
{
    private static readonly (string Id, Checks Check)[] s_all =
    [
        (ProtectionCatalog.Fingerprints, Checks.Fingerprints),
        (ProtectionCatalog.Headers, Checks.Headers),
        (ProtectionCatalog.Frames, Checks.Frames),
        (ProtectionCatalog.CrossOrigin, Checks.CrossOrigin),
        (ProtectionCatalog.Cookies, Checks.Cookies),
        (ProtectionCatalog.Errors, Checks.Errors),
        (ProtectionCatalog.Files, Checks.Files),
        (ProtectionCatalog.Methods, Checks.Methods),
        (ProtectionCatalog.StandardMethods, Checks.StandardMethods),
        (ProtectionCatalog.Http10, Checks.Http10),
        (ProtectionCatalog.Tools, Checks.Tools),
        (ProtectionCatalog.Scanners, Checks.Scanners),
        (ProtectionCatalog.Logins, Checks.Logins),
        (ProtectionCatalog.Rate, Checks.Rate),
        (ProtectionCatalog.Concurrency, Checks.Concurrency),
        (ProtectionCatalog.Scripted, Checks.Scripted),
        (ProtectionCatalog.FakeBots, Checks.FakeBots),
        (ProtectionCatalog.AiCrawlers, Checks.AiCrawlers),
        (ProtectionCatalog.Fingerprint, Checks.Fingerprint),
        (ProtectionCatalog.Challenge, Checks.Challenge),
        (ProtectionCatalog.Datacenter, Checks.Datacenter),
        (ProtectionCatalog.Signatures, Checks.Signatures),
        (ProtectionCatalog.Injection, Checks.Injection),
    ];

    public static Checks Of(string id)
    {
        foreach (var (known, check) in s_all)
        {
            if (string.Equals(known, id, StringComparison.Ordinal))
            {
                return check;
            }
        }

        return Checks.None;
    }

    public static string IdOf(Checks check)
    {
        foreach (var (id, known) in s_all)
        {
            if (known == check)
            {
                return id;
            }
        }

        return "rules";
    }

    public static Checks On(EffectiveProtection effective)
    {
        var on = Checks.Rules;
        foreach (var (id, check) in s_all)
        {
            if (effective.IsOn(id))
            {
                on |= check;
            }
        }

        return effective.Level is AppliedLevel.Off ? Checks.None : on;
    }
}
