using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;

namespace Datapoint.Apiary.Proxy.RateLimits;

public sealed class ClientRateLimiter
{
    public const int DefaultSets = 1 << 16;
    private const int Ways = 4;
    private const int Ipv6NetworkBytes = 8;
    private const int LockStripes = 1024;

    private readonly ClientCounter[] _counters;
    private readonly Lock[] _locks;
    private readonly int _sets;
    private readonly TimeProvider _time;

    public ClientRateLimiter(TimeProvider time)
        : this(time, DefaultSets)
    {
    }

    public ClientRateLimiter(TimeProvider time, int sets)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(sets, 1);
        _time = time;
        _sets = sets;
        _counters = new ClientCounter[sets * Ways];
        _locks = new Lock[Math.Min(sets, LockStripes)];
        for (var stripe = 0; stripe < _locks.Length; stripe++)
        {
            _locks[stripe] = new Lock();
        }
    }

    public bool TryAcquire(string scope, IPAddress? client, int perMinute, out TimeSpan retryAfter) =>
        TryAcquire(scope, client, perMinute, TimeSpan.FromMinutes(1), out retryAfter);

    public bool TryAcquire(string scope, IPAddress? client, int limit, TimeSpan period, out TimeSpan retryAfter)
    {
        retryAfter = TimeSpan.Zero;
        return client is null || limit <= 0 || TryAcquire(KeyOf(scope, client, limit, period), limit, period, out retryAfter);
    }

    public bool TryAcquireKey(string scope, string? client, int limit, TimeSpan period, out TimeSpan retryAfter)
    {
        retryAfter = TimeSpan.Zero;
        return string.IsNullOrEmpty(client) || limit <= 0 || TryAcquire(KeyOf(scope, client, limit, period), limit, period, out retryAfter);
    }

    private bool TryAcquire(ulong key, int limit, TimeSpan period, out TimeSpan retryAfter)
    {
        retryAfter = TimeSpan.Zero;
        var set = (int)((key >> 32) % (ulong)_sets);
        var now = _time.GetTimestamp();
        var window = (long)(period.TotalSeconds * _time.TimestampFrequency);
        var interval = Math.Max(1, window / limit);

        lock (_locks[set % _locks.Length])
        {
            ref var counter = ref Find(set, key, now);
            var next = Math.Max(counter.Theoretical, now) + interval;
            if (next - now > window)
            {
                retryAfter = TimeSpan.FromSeconds((double)(next - now - window) / _time.TimestampFrequency);
                return false;
            }

            counter.Theoretical = next;
            return true;
        }
    }

    private ref ClientCounter Find(int set, ulong key, long now)
    {
        var first = set * Ways;
        var freest = first;
        for (var way = first; way < first + Ways; way++)
        {
            if (_counters[way].Key == key)
            {
                return ref _counters[way];
            }

            if (_counters[way].Theoretical < _counters[freest].Theoretical)
            {
                freest = way;
            }
        }

        _counters[freest] = new ClientCounter { Key = key, Theoretical = now };
        return ref _counters[freest];
    }

    private static ulong KeyOf(string scope, IPAddress client, int limit, TimeSpan period)
    {
        Span<byte> address = stackalloc byte[16];
        var network = NetworkOf(client, address);
        var high = new HashCode();
        high.Add(0);
        high.Add(scope, StringComparer.Ordinal);
        high.AddBytes(network);
        high.Add(limit);
        high.Add(period);
        var low = new HashCode();
        low.Add(1);
        low.Add(scope, StringComparer.Ordinal);
        low.AddBytes(network);
        low.Add(limit);
        low.Add(period);
        return ((ulong)(uint)high.ToHashCode() << 32) | (uint)low.ToHashCode() | 1;
    }

    private static ulong KeyOf(string scope, string client, int limit, TimeSpan period)
    {
        var high = HashCode.Combine(2, string.GetHashCode(scope, StringComparison.Ordinal), string.GetHashCode(client, StringComparison.Ordinal), limit, period);
        var low = HashCode.Combine(3, string.GetHashCode(scope, StringComparison.Ordinal), string.GetHashCode(client, StringComparison.Ordinal), limit, period);
        return ((ulong)(uint)high << 32) | (uint)low | 1;
    }

    private static ReadOnlySpan<byte> NetworkOf(IPAddress client, Span<byte> buffer)
    {
        client.TryWriteBytes(buffer, out var written);
        var bytes = buffer[..written];
        if (client.IsIPv4MappedToIPv6)
        {
            return bytes[12..];
        }

        if (client.AddressFamily is AddressFamily.InterNetworkV6)
        {
            bytes[Ipv6NetworkBytes..].Clear();
        }

        return bytes;
    }

    [StructLayout(LayoutKind.Auto)]
    private struct ClientCounter
    {
        public ulong Key;
        public long Theoretical;
    }
}
