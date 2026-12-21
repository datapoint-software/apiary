using System.Net;

namespace Datapoint.Apiary.Proxy.Protection;

public sealed class ConcurrencyTable
{
    public const int DefaultSlots = 1 << 16;
    private readonly int[] _counts;
    private readonly int _mask;
    private readonly int _seed = System.Security.Cryptography.RandomNumberGenerator.GetInt32(int.MaxValue);

    public ConcurrencyTable(int slots = DefaultSlots)
    {
        if (slots <= 0 || (slots & (slots - 1)) != 0)
        {
            throw new ArgumentOutOfRangeException(nameof(slots), "Use a power of two.");
        }

        _counts = new int[slots];
        _mask = slots - 1;
    }

    public int Slot(IPAddress address) => Mix(AddressKeys.Hash(address, _seed)) & _mask;

    public int Slot(string key) => Mix(HashCode.Combine(_seed, string.GetHashCode(key, StringComparison.Ordinal))) & _mask;

    public bool TryEnter(int slot, int limit)
    {
        if (Interlocked.Increment(ref _counts[slot]) <= limit)
        {
            return true;
        }

        Interlocked.Decrement(ref _counts[slot]);
        return false;
    }

    public void Exit(int slot) => Interlocked.Decrement(ref _counts[slot]);

    public int Count(int slot) => Volatile.Read(ref _counts[slot]);

    private static int Mix(int hash) => (int)((uint)hash * 0x9E3779B1u >> 8);
}
