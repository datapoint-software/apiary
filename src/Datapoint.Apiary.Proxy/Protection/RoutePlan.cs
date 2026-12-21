using System.Security.Cryptography.X509Certificates;
using Datapoint.Apiary.Cluster.Protection;

namespace Datapoint.Apiary.Proxy.Protection;

public sealed class RoutePlan
{
    public required Guid RouteId { get; init; }

    public required AppliedLevel Level { get; init; }

    public required bool Monitor { get; init; }

    public required Checks On { get; init; }

    public required IReadOnlyList<ExemptionPlan> Exemptions { get; init; }

    public required IReadOnlyList<RulePlan> Rules { get; init; }

    public required RouteExtras Extras { get; init; }

    public required string Scope { get; init; }

    public X509Certificate2? Authority { get; init; }

    public int RequestsPerMinute => ProtectionCatalog.RequestsPerMinute(Level);

    public int ConcurrentRequests => ProtectionCatalog.ConcurrentRequests(Level);

    public bool Watches => (On & (Checks.Scanners | Checks.Logins)) != Checks.None;

    public bool Hardens => (On & (Checks.Fingerprints | Checks.Headers | Checks.Frames | Checks.CrossOrigin | Checks.Cookies | Checks.Errors)) != Checks.None
        || Extras.ContentSecurityPolicy is not null;

    public bool Has(Checks check) => (On & check) == check;
}
