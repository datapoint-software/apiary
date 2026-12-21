using Datapoint.Apiary.Cluster.Protection;

namespace Datapoint.Apiary.Management.Protection;

public sealed record ProtectionView(
    ProtectionLevel Level,
    ProtectionMode Mode,
    UnderAttack? Attack,
    UnderAttack? ReplicaAttack,
    ConnectionLimits Limits,
    TlsVersions Tls,
    UnknownHosts UnknownHosts,
    ProtectionUpgrade? Upgrade,
    bool HasCountryFile,
    bool CountryFileMissing,
    bool HasTrustedProxies,
    ProtectionStats Stats,
    IReadOnlyList<ProjectProtectionView> Projects,
    IReadOnlyList<RouteProtectionSummary> Routes);
