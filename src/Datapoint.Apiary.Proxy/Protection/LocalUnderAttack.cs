using Datapoint.Apiary.Cluster.Protection;

namespace Datapoint.Apiary.Proxy.Protection;

public sealed class LocalUnderAttack
{
    private UnderAttack? _attack;
    private int _version;

    public UnderAttack? Current => Volatile.Read(ref _attack);

    public int Version => Volatile.Read(ref _version);

    public void Start(UnderAttack attack)
    {
        Volatile.Write(ref _attack, attack);
        Interlocked.Increment(ref _version);
    }

    public void End()
    {
        Volatile.Write(ref _attack, null);
        Interlocked.Increment(ref _version);
    }
}
