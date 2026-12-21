using Datapoint.Apiary.Cluster.Protection;

namespace Datapoint.Apiary.Management.Protection;

public sealed record RouteProtectionView(
    Guid RouteId,
    string Host,
    AppliedLevel Level,
    ProtectionSource LevelSource,
    ProtectionMode Mode,
    ProtectionSource ModeSource,
    ProtectionLevel? OwnLevel,
    ProtectionMode? OwnMode,
    UnderAttack? Attack,
    IReadOnlyList<ProtectionStateView> Protections,
    IReadOnlyList<ProtectionExemption> Exceptions,
    RouteExtrasView Extras,
    bool HasCountryFile,
    bool HasSingleSignOn,
    bool HasDatacenterList,
    bool HasTrustedProxies);
