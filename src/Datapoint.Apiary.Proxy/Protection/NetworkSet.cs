using System.Buffers.Binary;
using System.Net;
using System.Net.Sockets;

namespace Datapoint.Apiary.Proxy.Protection;

public sealed class NetworkSet
{
    private readonly uint[] _v4Starts;
    private readonly uint[] _v4Ends;
    private readonly UInt128[] _v6Starts;
    private readonly UInt128[] _v6Ends;

    private NetworkSet(uint[] v4Starts, uint[] v4Ends, UInt128[] v6Starts, UInt128[] v6Ends)
    {
        _v4Starts = v4Starts;
        _v4Ends = v4Ends;
        _v6Starts = v6Starts;
        _v6Ends = v6Ends;
    }

    public static NetworkSet Empty { get; } = new([], [], [], []);

    public int Count => _v4Starts.Length + _v6Starts.Length;

    public bool IsEmpty => Count == 0;

    public static NetworkSet From(IEnumerable<string> entries)
    {
        var v4 = new List<(uint Start, uint End)>();
        var v6 = new List<(UInt128 Start, UInt128 End)>();
        foreach (var entry in entries)
        {
            if (Parse(entry) is not { } network)
            {
                continue;
            }

            Add(network, v4, v6);
        }

        var (v4Starts, v4Ends) = Merged(v4);
        var (v6Starts, v6Ends) = Merged(v6);
        return new NetworkSet(v4Starts, v4Ends, v6Starts, v6Ends);
    }

    public static NetworkSet Union(IReadOnlyList<NetworkSet> sets)
    {
        var v4 = new List<(uint Start, uint End)>();
        var v6 = new List<(UInt128 Start, UInt128 End)>();
        foreach (var set in sets)
        {
            for (var i = 0; i < set._v4Starts.Length; i++)
            {
                v4.Add((set._v4Starts[i], set._v4Ends[i]));
            }

            for (var i = 0; i < set._v6Starts.Length; i++)
            {
                v6.Add((set._v6Starts[i], set._v6Ends[i]));
            }
        }

        var (v4Starts, v4Ends) = Merged(v4);
        var (v6Starts, v6Ends) = Merged(v6);
        return new NetworkSet(v4Starts, v4Ends, v6Starts, v6Ends);
    }

    public static IPNetwork? Parse(string entry)
    {
        var text = entry.AsSpan().Trim();
        if (IPNetwork.TryParse(text, out var network))
        {
            return Normalized(network);
        }

        return IPAddress.TryParse(text, out var address) ? Normalized(new IPNetwork(address, address.GetAddressBytes().Length * 8)) : null;
    }

    public bool Contains(IPAddress? address)
    {
        if (address is null)
        {
            return false;
        }

        if (address.IsIPv4MappedToIPv6)
        {
            address = address.MapToIPv4();
        }

        Span<byte> bytes = stackalloc byte[16];
        if (!address.TryWriteBytes(bytes, out var written))
        {
            return false;
        }

        return written == 4
            ? Within(_v4Starts, _v4Ends, BinaryPrimitives.ReadUInt32BigEndian(bytes))
            : Within(_v6Starts, _v6Ends, BinaryPrimitives.ReadUInt128BigEndian(bytes));
    }

    private static IPNetwork Normalized(IPNetwork network) =>
        network.BaseAddress.IsIPv4MappedToIPv6 ? new IPNetwork(network.BaseAddress.MapToIPv4(), Math.Max(0, network.PrefixLength - 96)) : network;

    private static void Add(IPNetwork network, List<(uint, uint)> v4, List<(UInt128, UInt128)> v6)
    {
        var bytes = network.BaseAddress.GetAddressBytes();
        if (network.BaseAddress.AddressFamily == AddressFamily.InterNetwork)
        {
            var start = BinaryPrimitives.ReadUInt32BigEndian(bytes);
            var host = network.PrefixLength == 0 ? uint.MaxValue : (1u << (32 - network.PrefixLength)) - 1;
            v4.Add((start & ~host, (start & ~host) | host));
            return;
        }

        var value = BinaryPrimitives.ReadUInt128BigEndian(bytes);
        var mask = network.PrefixLength == 0 ? UInt128.MaxValue : (UInt128.One << (128 - network.PrefixLength)) - UInt128.One;
        v6.Add((value & ~mask, (value & ~mask) | mask));
    }

    private static (T[] Starts, T[] Ends) Merged<T>(List<(T Start, T End)> ranges) where T : struct, IComparable<T>, System.Numerics.IIncrementOperators<T>, System.Numerics.IMinMaxValue<T>
    {
        ranges.Sort((a, b) => a.Start.CompareTo(b.Start));
        var starts = new List<T>(ranges.Count);
        var ends = new List<T>(ranges.Count);
        foreach (var (start, end) in ranges)
        {
            if (ends.Count > 0 && (ends[^1].CompareTo(T.MaxValue) == 0 || start.CompareTo(Next(ends[^1])) <= 0))
            {
                ends[^1] = end.CompareTo(ends[^1]) > 0 ? end : ends[^1];
                continue;
            }

            starts.Add(start);
            ends.Add(end);
        }

        return ([.. starts], [.. ends]);
    }

    private static T Next<T>(T value) where T : System.Numerics.IIncrementOperators<T>
    {
        var next = value;
        return ++next;
    }

    private static bool Within<T>(T[] starts, T[] ends, T value) where T : IComparable<T>
    {
        var index = Array.BinarySearch(starts, value);
        if (index < 0)
        {
            index = ~index - 1;
        }

        return index >= 0 && value.CompareTo(ends[index]) <= 0;
    }
}
