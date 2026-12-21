namespace Datapoint.Apiary.Cluster.Protection;

public sealed record ConnectionLimits(
    int HeaderTimeoutSeconds = 10,
    int MinimumBytesPerSecond = 240,
    int ConnectionsPerAddress = 200,
    int StreamsPerConnection = 100,
    int HeaderKilobytes = 32)
{
    public static ConnectionLimits Default { get; } = new();
}
