namespace Datapoint.Apiary.Cluster.Protection;

public sealed record ClusterProtection(ProtectionLevel Level, ProtectionMode Mode)
{
    public static ClusterProtection NewCluster { get; } = new(ProtectionLevel.Standard, ProtectionMode.Enforce);

    public static ClusterProtection Upgraded { get; } = new(ProtectionLevel.Standard, ProtectionMode.Monitor);

    public UnderAttack? Attack { get; init; }

    public ConnectionLimits Limits { get; init; } = ConnectionLimits.Default;

    public TlsVersions Tls { get; init; }

    public UnknownHosts UnknownHosts { get; init; }

    public ProtectionUpgrade? Upgrade { get; init; }

    public string? ChallengeKey { get; init; }
}
